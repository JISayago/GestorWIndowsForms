using AccesoDatos;
using AccesoDatos.Entidades;
using Microsoft.EntityFrameworkCore;
using Servicios.Helpers.Movimiento;
using Servicios.Helpers.OpcionesPagos;
using Servicios.Helpers.Sistema.FiltrosConsulta;
using Servicios.Helpers.VentaEnum;
using Servicios.LogicaNegocio.Articulo.Marca.DTO;
using Servicios.LogicaNegocio.Cliente.DTO;
using Servicios.LogicaNegocio.CuentaCorriente.DTO;
using Servicios.LogicaNegocio.Empleado;
using Servicios.LogicaNegocio.Empleado.DTO;
using Servicios.LogicaNegocio.Gasto.DTO;
using Servicios.LogicaNegocio.Movimiento.DTO;
using Servicios.LogicaNegocio.Producto;
using Servicios.LogicaNegocio.Producto.DTO;
using Servicios.LogicaNegocio.Producto.Rubro.DTO;
using Servicios.LogicaNegocio.Venta;
using Servicios.LogicaNegocio.Venta.DTO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace Servicios.LogicaNegocio.Movimiento
{
    public class MovimientoServicio : IMovimientoServicio
    {
        // =====================================================================
        // ALTA DE MOVIMIENTOS (punto único)
        // Reglas: monto siempre positivo, número único, caja abierta obligatoria (CajaId en todos
        // los movimientos; AfectaCaja indica si movió efectivo), MovimientoOrigenId solo en reversas. No abre transacciones ni guarda:
        // el que llama es dueño del contexto, de la transacción y de SaveChanges.
        // =====================================================================

        public AccesoDatos.Entidades.Movimiento? Registrar(GestorContextDB context, NuevoMovimiento datos)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (datos == null) throw new ArgumentNullException(nameof(datos));

            if (string.IsNullOrWhiteSpace(datos.Prefijo))
                throw new ArgumentException("El movimiento necesita un prefijo para generar su número.", nameof(datos));

            if (datos.EntidadId <= 0)
                throw new Exception("El movimiento no puede crearse porque la entidad de origen no tiene un ID válido.");

            // Un movimiento de monto cero no aporta nada al libro: no se crea.
            var monto = Math.Abs(datos.Monto);
            if (monto == 0)
                return null;

            // Regla de caja: TODO movimiento ocurre con una caja abierta y queda asociado a ella,
            // afecte o no al efectivo (AfectaCaja solo dice si movió plata de la caja).
            var cajaId = ObtenerCajaAbiertaObligatoria(context, datos.CajaId);

            if (datos.MovimientoOrigenId.HasValue)
                ValidarReversa(context, datos);

            var movimiento = new AccesoDatos.Entidades.Movimiento
            {
                NumeroMovimiento = GenerarNumero(context, datos.Prefijo),
                TipoMovimiento = (int)datos.Tipo,
                Operacion = (int)datos.Operacion,
                Monto = monto,
                FechaMovimiento = DateTime.Now,
                TipoEntidad = (int)datos.Entidad,
                EntidadId = datos.EntidadId,
                AfectaCaja = datos.AfectaCaja,
                CajaId = cajaId,
                TipoPagoId = datos.TipoPagoId,
                MovimientoOrigenId = datos.MovimientoOrigenId,
                Detalle = string.IsNullOrWhiteSpace(datos.Detalle) ? null : datos.Detalle.Trim()
            };

            context.Movimientos.Add(movimiento);
            return movimiento;
        }

        /// <summary>
        /// Devuelve la caja con la que se registra el movimiento. Si el llamador indicó una, tiene que estar abierta;
        /// si no indicó ninguna, se usa la caja abierta actual. Sin caja abierta no se puede registrar nada.
        /// </summary>
        private static long ObtenerCajaAbiertaObligatoria(GestorContextDB context, long? cajaIdIndicada)
        {
            // Un id 0 o negativo equivale a "sin caja" (algunos flujos viejos pasaban 0).
            var cajaId = cajaIdIndicada.HasValue && cajaIdIndicada.Value > 0 ? cajaIdIndicada : null;

            var abierta = context.Cajas
                .AsNoTracking()
                .Where(c => !c.EstaCerrada && (cajaId == null || c.CajaId == cajaId))
                .OrderByDescending(c => c.FechaInicio)
                .Select(c => (long?)c.CajaId)
                .FirstOrDefault();

            if (!abierta.HasValue)
                throw new CajaCerradaException();

            return abierta.Value;
        }

        private static void ValidarReversa(GestorContextDB context, NuevoMovimiento datos)
        {
            var origenId = datos.MovimientoOrigenId!.Value;

            var original = context.Movimientos.FirstOrDefault(m => m.MovimientoId == origenId);

            if (original == null)
                throw new Exception("El movimiento que se quiere revertir no existe.");

            if (original.MovimientoOrigenId.HasValue)
                throw new Exception("No se puede revertir un movimiento que ya es una reversa.");

            if (original.TipoMovimiento == (int)datos.Tipo)
                throw new Exception("Una reversa debe ser del tipo contrario al movimiento original.");

            var yaRevertido =
                context.Movimientos.Any(m => m.MovimientoOrigenId == origenId) ||
                context.ChangeTracker.Entries<AccesoDatos.Entidades.Movimiento>()
                    .Any(e => e.State == EntityState.Added && e.Entity.MovimientoOrigenId == origenId);

            if (yaRevertido)
                throw new Exception("El movimiento ya fue revertido.");
        }

        /// <summary>
        /// Número único: PREFIJO-yyyyMMdd-000001. Cuenta lo ya guardado del día y lo agregado
        /// al contexto sin guardar, así varios movimientos de una misma operación no se pisan.
        /// </summary>
        private static string GenerarNumero(GestorContextDB context, string prefijo)
        {
            var baseNumero = $"{prefijo}-{DateTime.Now:yyyyMMdd}-";

            var guardados = context.Movimientos
                .Count(m => m.NumeroMovimiento.StartsWith(baseNumero));

            var pendientes = context.ChangeTracker.Entries<AccesoDatos.Entidades.Movimiento>()
                .Count(e => e.State == EntityState.Added &&
                            e.Entity.NumeroMovimiento.StartsWith(baseNumero, StringComparison.Ordinal));

            return $"{baseNumero}{guardados + pendientes + 1:D6}";
        }

        // =====================================================================
        // CREADORES POR CASO (usan Registrar)
        // =====================================================================

        public void RegistrarCobros(
            GestorContextDB context,
            TipoEntidadMovimiento entidad,
            long entidadId,
            bool esCancelacion,
            long cajaId,
            decimal montoCaja,
            IEnumerable<FormaPago>? pagos)
        {
            if (entidad != TipoEntidadMovimiento.Venta && entidad != TipoEntidadMovimiento.VentaLibre)
                throw new Exception("Tipo de entidad no válido para movimientos de venta.");

            if (entidadId <= 0)
                throw new Exception("El movimiento no puede crearse porque la venta no tiene un ID válido.");

            var prefijo = $"{(esCancelacion ? "CAN" : "MOV")}-{(entidad == TipoEntidadMovimiento.Venta ? "VENTA" : "VENTALIBRE")}";

            var distribucion = DistribucionCobros.Distribuir(montoCaja, pagos);

            // Cancelación de una venta anterior al libro nuevo (no hay cobros originales que revertir):
            // el efectivo que sale también tiene que existir en la caja.
            if (esCancelacion)
            {
                var efectivoADevolver = distribucion
                    .Where(d => d.Tipo == TipoDePago.Efectivo)
                    .Sum(d => d.Monto);

                ValidarEfectivoParaDevolucion(context, cajaId, efectivoADevolver);
            }

            foreach (var (tipoPago, monto) in distribucion)
            {
                Registrar(context, new NuevoMovimiento
                {
                    Prefijo = prefijo,
                    Tipo = esCancelacion ? TipoMovimiento.Egreso : TipoMovimiento.Ingreso,
                    Operacion = esCancelacion ? Operacion.Reversa : Operacion.Cobro,
                    Entidad = entidad,
                    EntidadId = entidadId,
                    Monto = monto,
                    AfectaCaja = true,
                    CajaId = cajaId,
                    TipoPagoId = ObtenerTipoPagoId(context, tipoPago)
                });
            }
        }

        public void RegistrarCargoCuentaCorriente(GestorContextDB context, long cuentaCorrienteId, decimal monto)
        {
            Registrar(context, new NuevoMovimiento
            {
                Prefijo = "CARGO-CTACTE",
                Tipo = TipoMovimiento.Egreso,
                Operacion = Operacion.CargoCuentaCorriente,
                Entidad = TipoEntidadMovimiento.CuentaCorriente,
                EntidadId = cuentaCorrienteId,
                Monto = monto,
                TipoPagoId = ObtenerTipoPagoId(context, TipoDePago.CtaCte)
            });
        }

        public void RegistrarCreditoCuentaCorriente(GestorContextDB context, long cuentaCorrienteId, decimal monto)
        {
            Registrar(context, new NuevoMovimiento
            {
                Prefijo = "CREDITO-CTACTE",
                Tipo = TipoMovimiento.Ingreso,
                Operacion = Operacion.CreditoCuentaCorriente,
                Entidad = TipoEntidadMovimiento.CuentaCorriente,
                EntidadId = cuentaCorrienteId,
                Monto = monto,
                TipoPagoId = ObtenerTipoPagoId(context, TipoDePago.CtaCte)
            });
        }

        public void RegistrarCargaSaldo(GestorContextDB context, long cuentaCorrienteId, long cajaId, decimal diferencia)
        {
            Registrar(context, new NuevoMovimiento
            {
                Prefijo = "CARGA-CTACTE",
                Tipo = diferencia >= 0 ? TipoMovimiento.Ingreso : TipoMovimiento.Egreso,
                Operacion = Operacion.CargaSaldo,
                Entidad = TipoEntidadMovimiento.CuentaCorriente,
                EntidadId = cuentaCorrienteId,
                Monto = diferencia,
                AfectaCaja = true,
                CajaId = cajaId,
                TipoPagoId = ObtenerTipoPagoId(context, TipoDePago.Efectivo)
            });
        }

        public AccesoDatos.Entidades.Movimiento? RegistrarPagoGasto(GestorContextDB context, long gastoId, bool afectaCaja, long? cajaId, TipoDePago tipoPago, decimal monto)
        {
            if (gastoId <= 0)
                throw new Exception("El movimiento no puede crearse porque el gasto no tiene un ID válido.");

            return Registrar(context, new NuevoMovimiento
            {
                Prefijo = "MOV-GASTO",
                Tipo = TipoMovimiento.Egreso,
                Operacion = Operacion.PagoGasto,
                Entidad = TipoEntidadMovimiento.Gasto,
                EntidadId = gastoId,
                Monto = monto,
                AfectaCaja = afectaCaja,
                CajaId = cajaId,
                TipoPagoId = ObtenerTipoPagoId(context, tipoPago)
            });
        }

        public AccesoDatos.Entidades.Movimiento? RegistrarReversa(GestorContextDB context, AccesoDatos.Entidades.Movimiento original, TipoEntidadMovimiento entidad, long entidadId, long? cajaId, string prefijo)
        {
            if (original == null) throw new ArgumentNullException(nameof(original));

            return Registrar(context, new NuevoMovimiento
            {
                Prefijo = prefijo,
                Tipo = original.TipoMovimiento == (int)TipoMovimiento.Ingreso ? TipoMovimiento.Egreso : TipoMovimiento.Ingreso,
                Operacion = Operacion.Reversa,
                Entidad = entidad,
                EntidadId = entidadId,
                Monto = original.Monto,
                AfectaCaja = original.AfectaCaja,
                CajaId = cajaId,
                TipoPagoId = original.TipoPagoId,
                MovimientoOrigenId = original.MovimientoId
            });
        }

        public bool RegistrarReversasDeCobros(GestorContextDB context, TipoEntidadMovimiento entidad, long entidadOriginalId, long entidadNuevaId, long? cajaId, string prefijo)
        {
            var originales = context.Movimientos
                .Include(m => m.TipoPago)
                .Where(m => m.TipoEntidad == (int)entidad
                         && m.EntidadId == entidadOriginalId
                         && m.AfectaCaja
                         && m.MovimientoOrigenId == null
                         && m.Operacion == (int)Operacion.Cobro)
                .OrderBy(m => m.MovimientoId)
                .ToList();

            if (originales.Count == 0)
                return false;

            if (!cajaId.HasValue || cajaId.Value <= 0)
                throw new CajaCerradaException("No hay una caja abierta. Abrí una caja para registrar la cancelación.");

            var efectivoADevolver = originales
                .Where(m => m.TipoPago != null && m.TipoPago.NumeroReferencia == (int)TipoDePago.Efectivo)
                .Sum(m => m.Monto);

            ValidarEfectivoParaDevolucion(context, cajaId.Value, efectivoADevolver);

            foreach (var original in originales)
                RegistrarReversa(context, original, entidad, entidadNuevaId, cajaId, prefijo);

            return true;
        }

        /// <summary>
        /// Una devolución en efectivo no puede dejar la caja en negativo: si el efectivo a devolver supera
        /// el disponible lanza <see cref="CajaSinEfectivoException"/> (los servicios de venta la convierten en un aviso).
        /// </summary>
        private void ValidarEfectivoParaDevolucion(GestorContextDB context, long cajaId, decimal efectivoADevolver)
        {
            if (efectivoADevolver <= 0)
                return;

            var disponible = ObtenerEfectivoDisponible(context, cajaId);

            if (efectivoADevolver > disponible)
                throw new CajaSinEfectivoException(efectivoADevolver, disponible);
        }

        /// <summary>
        /// Se suma efectivo a la caja abierta: Ingreso en efectivo que afecta la caja.
        /// El motivo queda guardado en <c>Movimiento.Detalle</c>.
        /// </summary>
        public AccesoDatos.Entidades.Movimiento? RegistrarAgregadoSaldoCaja(GestorContextDB context, long cajaId, decimal monto, string motivo)
        {
            if (cajaId <= 0)
                throw new Exception("El movimiento no puede crearse porque la caja no tiene un ID válido.");

            if (string.IsNullOrWhiteSpace(motivo))
                throw new Exception("El agregado de saldo necesita un motivo.");

            return Registrar(context, new NuevoMovimiento
            {
                Prefijo = "SALDO-CAJA",
                Tipo = TipoMovimiento.Ingreso,
                Operacion = Operacion.AgregadoSaldoCaja,
                Entidad = TipoEntidadMovimiento.Caja,
                EntidadId = cajaId,
                Monto = monto,
                AfectaCaja = true,
                CajaId = cajaId,
                TipoPagoId = ObtenerTipoPagoId(context, TipoDePago.Efectivo),
                Detalle = motivo
            });
        }

        public decimal ObtenerEfectivoDisponible(GestorContextDB context, long cajaId)
        {
            var efectivoId = ObtenerTipoPagoId(context, TipoDePago.Efectivo);

            var saldoInicial = context.Cajas
                .Where(c => c.CajaId == cajaId)
                .Select(c => c.SaldoInicial)
                .FirstOrDefault();

            var enEfectivo = context.Movimientos
                .Where(m => m.AfectaCaja && m.CajaId == cajaId && m.TipoPagoId == efectivoId);

            var ingresos = enEfectivo
                .Where(m => m.TipoMovimiento == (int)TipoMovimiento.Ingreso)
                .Sum(m => (decimal?)m.Monto) ?? 0m;

            var egresos = enEfectivo
                .Where(m => m.TipoMovimiento == (int)TipoMovimiento.Egreso)
                .Sum(m => (decimal?)m.Monto) ?? 0m;

            return saldoInicial + ingresos - egresos;
        }

        private static long ObtenerTipoPagoId(GestorContextDB context, TipoDePago tipoPago)
        {
            var numero = (int)tipoPago;

            var id = context.TiposPago
                .AsNoTracking()
                .Where(t => t.NumeroReferencia == numero && !t.EstaEliminado)
                .Select(t => (long?)t.TipoPagoId)
                .FirstOrDefault();

            if (!id.HasValue)
                throw new Exception($"No se encontró el tipo de pago '{tipoPago}'.");

            return id.Value;
        }

        public ResultadoPaginacion<MovimientoDTO> ObtenerMovimientos(FiltroConsulta filtros)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);
            string collation = "Latin1_General_CI_AI";

            var query = context.Movimientos
                .AsNoTracking()
                .AsQueryable();

            // =========================================================
            // 📅 DETECCIÓN DEL FILTRO MANUAL DE FECHAS
            // =========================================================

            bool usaFechas =
                filtros.FechaDesde.HasValue ||
                filtros.FechaHasta.HasValue;

            bool hayFiltroManual =
                usaFechas &&
                filtros.Filtro3?.ToString() == "FECHA";

            // =========================================================
            // BÚSQUEDA (sin distinguir mayúsculas ni acentos)
            // =========================================================

            if (!string.IsNullOrWhiteSpace(filtros.TextoBuscar))
            {
                var texto = filtros.TextoBuscar.Trim();

                query = query.Where(x =>
                    x.NumeroMovimiento != null &&
                    EF.Functions.Collate(
                        x.NumeroMovimiento,
                        collation
                    ).Contains(texto));
            }

            // =========================================================
            // TIPO MOVIMIENTO / DETALLE (cbx2)
            // =========================================================

            var filtroTipo = filtros.Filtro2?.ToString();

            if (!string.IsNullOrWhiteSpace(filtroTipo))
            {
                if (filtroTipo.StartsWith("TM_") &&
                    int.TryParse(filtroTipo.Substring(3), out var tipo))
                {
                    query = query.Where(x =>
                        x.TipoMovimiento == tipo);
                }
                else if (filtroTipo.StartsWith("TMD_") &&
                         int.TryParse(filtroTipo.Substring(4), out var detalle))
                {
                    query = query.Where(x =>
                        x.Operacion == detalle);
                }
            }

            // =========================================================
            // FILTRO FECHAS
            // =========================================================

            if (hayFiltroManual)
            {
                if (filtros.FechaDesde.HasValue)
                {
                    var desde = filtros.FechaDesde.Value.Date;

                    query = query.Where(x =>
                        x.FechaMovimiento >= desde);
                }

                if (filtros.FechaHasta.HasValue)
                {
                    var hasta = filtros.FechaHasta.Value.Date.AddDays(1);

                    query = query.Where(x =>
                        x.FechaMovimiento < hasta);
                }
            }
            else if (!filtros.Bool1)
            {
                // Sin filtro manual: ventana de 2 meses. Bool1 = "Ver todo el historial".
                var desde = DateTime.Now.AddMonths(-2);

                query = query.Where(x =>
                    x.FechaMovimiento >= desde);
            }

            // =========================================================
            // TOTAL
            // =========================================================

            var total = query.Count();

            // =========================================================
            // PAGINACIÓN
            // =========================================================

            var totalPaginas =
                (int)Math.Ceiling((double)total / filtros.PageSize);

            if (totalPaginas <= 0)
                totalPaginas = 1;

            if (filtros.Page > totalPaginas)
                filtros.Page = totalPaginas;

            if (filtros.Page < 1)
                filtros.Page = 1;

            // =========================================================
            // ORDENAMIENTO GLOBAL
            // =========================================================

            switch (filtros.OrdenarPor)
            {
                case "MovimientoId":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => x.MovimientoId)
                        : query.OrderByDescending(x => x.MovimientoId);

                    break;

                case "NumeroMovimiento":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => EF.Functions.Collate(x.NumeroMovimiento, collation))
                               .ThenBy(x => x.MovimientoId)
                        : query.OrderByDescending(x => EF.Functions.Collate(x.NumeroMovimiento, collation))
                               .ThenBy(x => x.MovimientoId);

                    break;

                case "TipoMovimiento":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => x.TipoMovimiento)
                               .ThenBy(x => x.MovimientoId)
                        : query.OrderByDescending(x => x.TipoMovimiento)
                               .ThenBy(x => x.MovimientoId);

                    break;

                case "Operacion":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => x.Operacion)
                               .ThenBy(x => x.MovimientoId)
                        : query.OrderByDescending(x => x.Operacion)
                               .ThenBy(x => x.MovimientoId);

                    break;

                case "Monto":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => x.Monto)
                               .ThenBy(x => x.MovimientoId)
                        : query.OrderByDescending(x => x.Monto)
                               .ThenBy(x => x.MovimientoId);

                    break;

                case "FechaMovimiento":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => x.FechaMovimiento)
                               .ThenBy(x => x.MovimientoId)
                        : query.OrderByDescending(x => x.FechaMovimiento)
                               .ThenBy(x => x.MovimientoId);

                    break;

                case "EntidadId":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => x.EntidadId)
                               .ThenBy(x => x.MovimientoId)
                        : query.OrderByDescending(x => x.EntidadId)
                               .ThenBy(x => x.MovimientoId);

                    break;

                case "TipoEntidad":

                    query = filtros.Ascendente
                        ? query.OrderBy(x => x.TipoEntidad)
                               .ThenBy(x => x.MovimientoId)
                        : query.OrderByDescending(x => x.TipoEntidad)
                               .ThenBy(x => x.MovimientoId);

                    break;

                default:

                    // Orden predeterminado original.
                    query = query
                        .OrderByDescending(x => x.FechaMovimiento)
                        .ThenByDescending(x => x.MovimientoId);

                    break;
            }

            // =========================================================
            // DATA
            // =========================================================

            var data = query
                .Skip((filtros.Page - 1) * filtros.PageSize)
                .Take(filtros.PageSize)
                .Select(x => new MovimientoDTO
                {
                    MovimientoId = x.MovimientoId,

                    NumeroMovimiento = x.NumeroMovimiento,

                    TipoMovimiento = x.TipoMovimiento,

                    Operacion = x.Operacion,

                    Monto = x.Monto,

                    FechaMovimiento = x.FechaMovimiento,


                    EntidadId = x.EntidadId,

                    TipoEntidad = x.TipoEntidad
                })
                .ToList();

            // =========================================================
            // RESULTADO
            // =========================================================

            return new ResultadoPaginacion<MovimientoDTO>
            {
                Items = data,
                TotalRegistros = total,
                Page = filtros.Page,
                PageSize = filtros.PageSize
            };
        }
        public MovimientoHelperDTO ObtenerDatosParaMovimientoConsulta(long movimientoId)
        {
            // Usamos 'using' para asegurar que la conexión se libere correctamente
            using var context = new GestorContextDBFactory().CreateDbContext(null);

            var movimiento = context.Movimientos
                .AsNoTracking()
                .Where(m => m.MovimientoId == movimientoId)
                .Select(m => new MovimientoHelperDTO
                {
                    // --- 1. PROPIEDADES BASE DEL MOVIMIENTO ---
                    MovimientoId = m.MovimientoId,
                    NumeroMovimiento = m.NumeroMovimiento,
                    Monto = m.Monto,
                    TipoMovimiento = m.TipoMovimiento,
                    Operacion = m.Operacion,
                    FechaMovimiento = m.FechaMovimiento,
                    EntidadId = m.EntidadId,
                    TipoEntidad = m.TipoEntidad,
                    Detalle = m.Detalle,

                    // --- 2. MAPEO CONDICIONAL PARA VENTA ---
                    Venta = m.TipoEntidad == (int)TipoEntidadMovimiento.Venta && m.EntidadId.HasValue
                        ? context.Ventas
                            .Where(v => v.VentaId == m.EntidadId.Value)
                            .Select(v => new VentaDTO
                            {
                                VentaId = v.VentaId,
                                NumeroVenta = v.NumeroVenta,
                                FechaVenta = v.FechaVenta,
                                Total = v.Total,
                                TotalSinDescuento = v.TotalSinDescuento,
                                Descuento = v.Descuento,
                                IdCliente = v.IdCliente,
                                Estado = v.Estado,
                                Detalle = v.Detalle,
                                Items = v.DetallesVentas.Select(i => new ItemVentaDTO
                                {
                                    ItemId = i.DetalleVentaId,
                                    Cantidad = i.Cantidad,
                                    PrecioVenta = i.PrecioUnitarioOriginal,
                                    PrecioOferta = i.PrecioUnitarioFinal,
                                    Descripcion = i.Descripcion,
                                    EsOferta = i.EsOferta,
                                    //EsOfertaPorGrupo = i.EsOfertaPorGrupo
                                }).ToList()
                            }).FirstOrDefault()
                        : null,

                    // --- 3. MAPEO CONDICIONAL PARA GASTO ---
                    Gasto = m.TipoEntidad == (int)TipoEntidadMovimiento.Gasto && m.EntidadId.HasValue
                        ? context.Gastos
                            .Where(g => g.GastoId == m.EntidadId.Value)
                            .Select(g => new GastoDTO
                            {
                                GastoId = g.GastoId,
                                NumeroGasto = g.NumeroGasto,
                                IdEmpleado = g.IdEmpleado,
                                // Concatenación segura para EF Core
                                NombreEmpleado = g.Empleado.Persona.Nombre + " " + g.Empleado.Persona.Apellido ?? "NO NAME",
                                CategoriaGasto = g.CategoriaGasto,
                                FechaGasto = g.FechaGasto,
                                FechaRegistro = g.FechaRegistro,
                                MontoTotal = g.MontoTotal,
                                MontoPagado = g.MontoPagado,
                                EstadoGasto = g.EstadoGasto,
                                Detalle = g.Detalle ?? "Sin Detalle"
                            }).FirstOrDefault()
                        : null,

                    // --- 4. MAPEO CONDICIONAL PARA CUENTA CORRIENTE ---
                    CuentaCorriente = m.TipoEntidad == (int)TipoEntidadMovimiento.CuentaCorriente && m.EntidadId.HasValue
                    ? context.CuentaCorriente
                        .Where(cc => cc.CuentaCorrienteId == m.EntidadId.Value)
                        .Select(cc => new CuentaCorrienteDTO
                        {
                        CuentaCorrienteId = cc.CuentaCorrienteId,
                        NombreCuentaCorriente = cc.NombreCuentaCorriente,
                        Saldo = cc.Saldo,
                        LimiteDeuda = cc.LimiteDeuda,
                        EstaEliminado = cc.EstaEliminado,
                        LimiteDeudaActivo = cc.LimiteDeudaActivo,
                        FechaVencimiento = cc.FechaVencimiento,
                        FechaCreacion = cc.FechaCreacion,
                        FechaActivacion = cc.FechaActivacion,
                        ConDeuda = cc.ConDeuda,
                        EstadoCtaCte = cc.EstadoCuentaCorriente,
                        ClienteId = cc.ClienteId,
                        // Navegación hacia el nombre del cliente
                        NombreCliente = cc.Cliente.Persona.Nombre + " " + cc.Cliente.Persona.Apellido,
                        // Datos de contacto ya existentes en Persona/Cliente, sin mapear hasta ahora
                        NumeroCliente = cc.Cliente.NumeroCliente,
                        TelefonoCliente = cc.Cliente.Persona.Telefono,
                        EmailCliente = cc.Cliente.Persona.Email,
                        // Mapeo de DNI autorizados (asumiendo relación o lista)
                        DniAutorizados = cc.CuentaCorrienteAutorizado.Select(a => a.Dni.ToString()).ToList(),

                        // Tipo del movimiento padre (Ingreso/Egreso), para distinguir "Carga de
                        // saldo" de "Compra a cuenta" sin necesitar vincular la venta puntual.
                        TipoMovimientoPadre = m.TipoMovimiento,

                        // Últimos 5 movimientos de esta misma cuenta (sin el actual), para dar
                        // contexto temporal. Consulta correlacionada, no requiere nueva columna.
                        HistorialReciente = context.Movimientos
                            .Where(mh => mh.TipoEntidad == (int)TipoEntidadMovimiento.CuentaCorriente
                                      && mh.EntidadId == cc.CuentaCorrienteId
                                      && mh.MovimientoId != m.MovimientoId)
                            .OrderByDescending(mh => mh.FechaMovimiento)
                            .Take(5)
                            .Select(mh => new MovimientoResumenCtaCteDTO
                            {
                                NumeroMovimiento = mh.NumeroMovimiento,
                                FechaMovimiento = mh.FechaMovimiento,
                                Monto = mh.Monto,
                                TipoMovimiento = mh.TipoMovimiento
                            }).ToList()
                        }).FirstOrDefault()
                       : null

                })
                .FirstOrDefault();

            return movimiento;
        }
    }
}
