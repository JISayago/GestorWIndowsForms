using AccesoDatos;
using AccesoDatos.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Servicios.Helpers.Producto;
using Servicios.Helpers.Sistema;
using Servicios.Helpers.Sistema.FiltrosConsulta;
using Servicios.LogicaNegocio.Articulo.Marca.DTO;
using Servicios.LogicaNegocio.Producto.DTO;
using Servicios.LogicaNegocio.Venta.DTO;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Linq;
using System.Runtime.Serialization.Formatters;
using System.Text;
using System.Threading.Tasks;
using System.Transactions;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Servicios.LogicaNegocio.Producto.Lote
{
    public class LoteServicio : ILoteServicio
    {
    private readonly ProductoServicio _productoServicio = new ProductoServicio();

        // Implementar métodos para gestionar lotes de productos, como:
        // - Crear un nuevo lote para un producto específico. DONE
        // - Obtener lotes por producto, incluyendo información sobre stock, fecha de vencimiento, etc. DONE
        // - Actualizar el stock de un lote específico.
        // - Eliminar o marcar como inactivo un lote cuando ya no esté disponible. DONE
        // - Controlar el vencimiento de los lotes y notificar cuando un lote esté próximo a vencer o ya haya vencido.
        // - Integrar la gestión de lotes con el sistema de ventas para asegurar que se descuenten los lotes correctos al realizar una venta.
        // - Implementar validaciones para asegurar que no se puedan crear lotes con fechas de vencimiento pasadas o con stock negativo.
        // - Integrar la gestión de lotes con el sistema de inventario para asegurar que el stock se actualice correctamente al recibir nuevos lotes o al realizar ventas.

        public EstadoOperacion CrearLote(LoteDTO loteACrear)
        {
            var context = new GestorContextDBFactory().CreateDbContext(null);

            if (context.Lotes.Any(p => p.NumeroLote == loteACrear.NumeroLote))
                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = "Ya existe una lote igual"
                };
            
            //el numero de lote y el nombre debeerian ser autogenerados, y con la posibiiidad de cambiar

            var nuevoLote = new AccesoDatos.Entidades.Lote
            {
                IdProducto = loteACrear.IdProducto,
                StockIncial = loteACrear.StockInicial,
                StockActual = loteACrear.StockActual,
                NumeroLote = loteACrear.NumeroLote,
                Descripcion = loteACrear.Descripcion,
                FechaAlta = loteACrear.FechaAlta,
                FechaVencimiento = loteACrear.FechaVencimiento,
                EstaVencido = loteACrear.EstaVencido,
                EstaActivo = loteACrear.EstaActivo,
                EstaEliminado = false
            };
            
            context.Lotes.Add(nuevoLote);

            ActualizarStockEnProductoConLotes(loteACrear.IdProducto, context, nuevoLote.StockActual);
            _productoServicio.ModificarEstadoStockProductos(context);

            context.SaveChanges();

            return new EstadoOperacion
            {
                Exitoso = true,
                Mensaje = "Lote creado correctamente.",
                EntidadId = nuevoLote.LoteId
            };
        }

        public ResultadoPaginacion<LoteDTO> ObtenerLotes(FiltroConsulta filtros)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);
            string collation = "Latin1_General_CI_AI";
            var query = context.Lotes
                .AsNoTracking()
                .Include(x => x.Producto)
                .AsQueryable();

            // 🔴 HISTORICOS
            if (filtros.Bool2)
            {
                var fechaLimite = DateTime.Now.AddMonths(-6);

                query = query.Where(x =>
                    !x.EstaEliminado ||
                    (
                        x.EstaEliminado &&
                        x.FechaVencimiento >= fechaLimite
                    ));
            }
            else
            {
                // comportamiento normal
                query = query.Where(x => !x.EstaEliminado);
            }

            // 🔍 BUSQUEDA
            if (!string.IsNullOrWhiteSpace(filtros.TextoBuscar))
            {
                var texto = filtros.TextoBuscar.Trim();

                switch (filtros.Filtro1?.ToString())
                {
                    case "Producto":

                        query = query.Where(x =>
                            x.Producto != null &&
                            x.Producto.Descripcion != null &&
                            EF.Functions.Collate(x.Producto.Descripcion, collation)
                                .Contains(texto));

                        break;

                    case "NumeroLote":

                        query = query.Where(x =>
                            x.NumeroLote != null &&
                            EF.Functions.Collate(x.NumeroLote, collation)
                                .Contains(texto));

                        break;

                    default:

                        query = query.Where(x =>
                            (x.NumeroLote != null &&
                             EF.Functions.Collate(x.NumeroLote, collation).Contains(texto))
                            ||
                            (x.Producto != null &&
                             x.Producto.Descripcion != null &&
                             EF.Functions.Collate(x.Producto.Descripcion, collation).Contains(texto)));

                        break;
                }
            }

            // 📌 FILTRO ESTADO
            if (!filtros.Bool2)
            {
                switch (filtros.Filtro2?.ToString())
                {
                    case "Activo":

                        query = query.Where(x =>
                            x.EstaActivo);

                        break;

                    case "Desactivado":

                        query = query.Where(x =>
                            !x.EstaActivo);

                        break;

                    case "Vencido":

                        query = query.Where(x =>
                            x.EstaVencido);

                        break;

                    case "Valido":

                        query = query.Where(x =>
                            !x.EstaVencido);

                        break;

                    default:

                        // 🔹 DEFAULT
                        // Solo activos y válidos

                        if (filtros.Bool1)
                        {
                            query = query.Where(x =>
                                x.EstaVencido);
                        }
                        else
                        {
                            query = query.Where(x =>
                                x.EstaActivo &&
                                !x.EstaVencido);
                        }

                        break;
                }
            }

            // 📅 TIPO FECHA
            var tipoFecha = string.IsNullOrWhiteSpace(filtros.Filtro3?.ToString())
                ? "Alta"
                : filtros.Filtro3.ToString();

            // 📅 FILTRO FECHAS
            if (tipoFecha == "Alta")
            {
                if (filtros.FechaDesde.HasValue)
                {
                    query = query.Where(x =>
                        x.FechaAlta >= filtros.FechaDesde.Value);
                }

                if (filtros.FechaHasta.HasValue)
                {
                    var hasta = filtros.FechaHasta.Value.AddDays(1);

                    query = query.Where(x =>
                        x.FechaAlta < hasta);
                }
            }

            if (tipoFecha == "Vencimiento")
            {
                query = query.Where(x =>
                    x.FechaVencimiento.HasValue);

                if (filtros.FechaDesde.HasValue)
                {
                    query = query.Where(x =>
                        x.FechaVencimiento.Value >= filtros.FechaDesde.Value);
                }

                if (filtros.FechaHasta.HasValue)
                {
                    var hasta = filtros.FechaHasta.Value.AddDays(1);

                    query = query.Where(x =>
                        x.FechaVencimiento.Value < hasta);
                }
            }

            // 📊 TOTAL
            var total = query.Count();

            // 🔴 CONTROL PAGINACION
            var totalPaginas = (int)Math.Ceiling((double)total / filtros.PageSize);

            if (totalPaginas <= 0)
                totalPaginas = 1;

            if (filtros.Page > totalPaginas)
                filtros.Page = totalPaginas;

            if (filtros.Page < 1)
                filtros.Page = 1;


            // =========================================================
            // 📌 ORDENAMIENTO GLOBAL
            // =========================================================
            IQueryable<AccesoDatos.Entidades.Lote> queryOrdenado;

            switch (filtros.OrdenarPor)
            {
                case "Id":
                case "LoteId":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => x.LoteId)
                        : query.OrderByDescending(x => x.LoteId);

                    break;

                case "IdProducto":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => x.IdProducto)
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => x.IdProducto)
                               .ThenBy(x => x.LoteId);

                    break;

                case "NombreProducto":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => EF.Functions.Collate(x.Producto.Descripcion, collation))
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => EF.Functions.Collate(x.Producto.Descripcion, collation))
                               .ThenBy(x => x.LoteId);

                    break;

                case "NumeroLote":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => EF.Functions.Collate(x.NumeroLote, collation))
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => EF.Functions.Collate(x.NumeroLote, collation))
                               .ThenBy(x => x.LoteId);

                    break;

                case "Descripcion":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => EF.Functions.Collate(x.Descripcion, collation))
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => EF.Functions.Collate(x.Descripcion, collation))
                               .ThenBy(x => x.LoteId);

                    break;

                case "FechaAlta":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => x.FechaAlta)
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => x.FechaAlta)
                               .ThenBy(x => x.LoteId);

                    break;

                case "FechaVencimiento":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => x.FechaVencimiento)
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => x.FechaVencimiento)
                               .ThenBy(x => x.LoteId);

                    break;

                case "StockInicial":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => x.StockIncial)
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => x.StockIncial)
                               .ThenBy(x => x.LoteId);

                    break;

                case "StockActual":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => x.StockActual)
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => x.StockActual)
                               .ThenBy(x => x.LoteId);

                    break;

                case "EstaVencido":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => x.EstaVencido)
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => x.EstaVencido)
                               .ThenBy(x => x.LoteId);

                    break;

                case "EstaActivo":

                    queryOrdenado = filtros.Ascendente
                        ? query.OrderBy(x => x.EstaActivo)
                               .ThenBy(x => x.LoteId)
                        : query.OrderByDescending(x => x.EstaActivo)
                               .ThenBy(x => x.LoteId);

                    break;

                default:

                    // Orden predeterminado original.
                    if (tipoFecha == "Vencimiento")
                    {
                        queryOrdenado = query
                            .OrderBy(x => x.FechaVencimiento ?? DateTime.MaxValue)
                            .ThenBy(x => x.LoteId);
                    }
                    else
                    {
                        queryOrdenado = query
                            .OrderByDescending(x => x.FechaAlta)
                            .ThenBy(x => x.LoteId);
                    }

                    break;
            }

            // 📦 DATA
            var data = queryOrdenado
                .Skip((filtros.Page - 1) * filtros.PageSize)
                .Take(filtros.PageSize)
                .Select(x => new LoteDTO
                {
                    Id = x.LoteId,
                    IdProducto = x.IdProducto,

                    NumeroLote = x.NumeroLote,
                    Descripcion = x.Descripcion,

                    FechaAlta = x.FechaAlta,
                    FechaVencimiento = x.FechaVencimiento,

                    StockInicial = x.StockIncial,
                    StockActual = x.StockActual,

                    EstaVencido = x.EstaVencido,
                    EstaActivo = x.EstaActivo,

                    NombreProducto = x.Producto.Descripcion
                })
                .ToList();

            return new ResultadoPaginacion<LoteDTO>
            {
                Items = data,
                TotalRegistros = total,
                Page = filtros.Page,
                PageSize = filtros.PageSize
            };
        }
        public EstadoOperacion ModficiarLote(LoteDTO loteDto, long loteId)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);
            using var transaction = context.Database.BeginTransaction();

            try
            {
                var loteEditar = context.Lotes
                        .Include(x => x.Producto)
                        .FirstOrDefault(x => x.LoteId == loteId);

                if (loteEditar == null)
                {
                    return new EstadoOperacion
                    {
                        Exitoso = false,
                        Mensaje = "Lote no encontrado."
                    };
                }

                loteEditar.NumeroLote = loteDto.NumeroLote;
                loteEditar.StockIncial = loteDto.StockInicial;
                loteEditar.StockActual = loteDto.StockActual;
                loteEditar.Descripcion = loteDto.Descripcion;
                loteEditar.FechaVencimiento = loteDto.FechaVencimiento;
                loteEditar.EstaVencido = loteDto.EstaVencido;
                loteEditar.EstaActivo = loteDto.EstaActivo;

                context.SaveChanges();

                ActualizarStockEnProductoConLotes(loteDto.IdProducto, context);
                _productoServicio.ModificarEstadoStockProductos(context);

                context.SaveChanges();

                transaction.Commit();

                return new EstadoOperacion
                {
                    Exitoso = true,
                    Mensaje = $"El lote {loteEditar.NumeroLote} de {loteEditar.Producto.Descripcion} fue modificado correctamente."
                };
            }
            catch (Exception ex)
            {
                transaction.Rollback();

                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = $"Error al modificar lote: {ex.Message}"
                };
            }
        }

        public EstadoOperacion EliminarLote(long loteId)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);
            using var transaction = context.Database.BeginTransaction();

            try
            {
                var loteEliminar = context.Lotes
                        .Include(x => x.Producto)
                        .FirstOrDefault(x => x.LoteId == loteId);

                if (loteEliminar == null)
                {
                    return new EstadoOperacion
                    {
                        Exitoso = false,
                        Mensaje = "Lote no encontrado."
                    };
                }

                loteEliminar.EstaEliminado = true;

                context.SaveChanges();

                ActualizarStockEnProductoConLotes(loteEliminar.IdProducto, context);
                _productoServicio.ModificarEstadoStockProductos(context);

                context.SaveChanges();

                transaction.Commit();

                return new EstadoOperacion
                {
                    Exitoso = true,
                    Mensaje = $"El lote {loteEliminar.NumeroLote} de {loteEliminar.Producto.Descripcion} fue eliminado correctamente."
                };
            }
            catch (Exception ex)
            {
                transaction.Rollback();

                return new EstadoOperacion
                {
                    Exitoso = false,
                    Mensaje = $"Error al eliminar lote: {ex.Message}"
                };
            }
        }

        public IEnumerable<LoteDTO> ObtenerLotesEliminados(string cadenabuscar, string columna)
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);

            var query = context.Lotes
                .Include(e => e.Producto)
                .AsNoTracking()
                .Where(e => e.EstaEliminado);

            /*if (!string.IsNullOrWhiteSpace(cadenabuscar))
            {
                switch (columna)
                {
                    case "MarcaNombre":
                        query = query.Where(e => e.Marca.Nombre.Contains(cadenabuscar));
                        break;

                    case "RubroNombre":
                        query = query.Where(e => e.Rubro.Nombre.Contains(cadenabuscar));
                        break;

                    case "Codigo":
                        query = query.Where(e => e.Codigo.Contains(cadenabuscar));
                        break;

                    case "CodigoBarra":
                        query = query.Where(e => e.CodigoBarra.Contains(cadenabuscar));
                        break;

                    default:
                        query = query.Where(e => e.Descripcion.Contains(cadenabuscar));
                        break;
                }
            }*/

            return query
                .ToList()
                .Select(e => new LoteDTO
                {
                    Id = e.LoteId,
                    IdProducto = e.IdProducto,
                    StockInicial = e.StockIncial,
                    StockActual = e.StockActual,
                    NumeroLote = e.NumeroLote,
                    Descripcion = e.Descripcion,
                    FechaAlta = e.FechaAlta,
                    FechaVencimiento = e.FechaVencimiento,
                    EstaVencido = e.EstaVencido,
                    EstaActivo = e.EstaActivo,
                    NombreProducto = e.Producto.Descripcion
                })
                .ToList();
        }

        public LoteDTO ObtenerLotePorId(long loteId)
        {
            var context = new GestorContextDBFactory().CreateDbContext(null);

            var lote = context.Lotes.Include(l => l.Producto)
                .FirstOrDefault(l => l.LoteId == loteId);

            //TODO: validar que no sea null
            var loteDTO = new LoteDTO
            {
                Id = lote.LoteId,
                IdProducto = lote.IdProducto,
                StockInicial = lote.StockIncial,
                StockActual = lote.StockActual,
                NumeroLote = lote.NumeroLote,
                Descripcion = lote.Descripcion,
                FechaAlta = lote.FechaAlta,
                FechaVencimiento = lote.FechaVencimiento,
                EstaVencido = lote.EstaVencido,
                EstaActivo = lote.EstaActivo,
                NombreProducto = lote.Producto.Descripcion
            };
            return loteDTO;
        }


        public List<LoteDTO> ObtenerLotesDeUnProducto(long productoId)
        {
           var context = new GestorContextDBFactory().CreateDbContext(null);

           var lotes = context.Lotes.Where(l => l.IdProducto == productoId).ToList();
            //validar que no sea null

            List<LoteDTO> listaLotes = lotes.Select(l => new LoteDTO
            {
                Id = l.LoteId,
                IdProducto = l.IdProducto,
                StockInicial = l.StockIncial,
                StockActual = l.StockActual,
                NumeroLote = l.NumeroLote,
                Descripcion = l.Descripcion,
                FechaAlta = l.FechaAlta,
                FechaVencimiento = l.FechaVencimiento,
                EstaVencido = l.EstaVencido,
                EstaActivo = l.EstaActivo
            }).ToList();

            return listaLotes;
        }
        
        public List<DetalleVentaLoteDTO> DescontarStockLoteFifoLifo(decimal cantidadADescontar, long productoId, bool tieneFechaVencimiento)
        {
            var context = new GestorContextDBFactory().CreateDbContext(null);

            var detallesLotes = new List<DetalleVentaLoteDTO>();

            var lote = ObtenerLoteFefoLifo(productoId, tieneFechaVencimiento, context);


            //TODO: verificar si el stock total de los lotes activos es suficiente para cubrir la cantiadad
            while (cantidadADescontar > 0 && lote != null)
            {
                decimal cantidadConsumida;

                if (lote.StockActual >= cantidadADescontar)
                {
                    cantidadConsumida = cantidadADescontar;
                    lote.StockActual -= cantidadADescontar;
                    cantidadADescontar = 0;
                }
                else
                {
                    cantidadConsumida = lote.StockActual;
                    cantidadADescontar -= lote.StockActual;
                    lote.StockActual = 0;
                }

                // 👉 Crear detalle por cada lote usado
                detallesLotes.Add(new DetalleVentaLoteDTO
                {
                    IdProducto = productoId,
                    IdLote = lote.LoteId,
                    Cantidad = cantidadConsumida
                });

                context.SaveChanges();

                if (cantidadADescontar > 0)
                {
                    lote = ObtenerLoteFefoLifo(productoId, tieneFechaVencimiento, context);
                }
            }

            context.SaveChanges();

            return detallesLotes;
        }
        public void RestaurarStockLoteFifoLifo(decimal cantidadARestaurar, List<long> loteId, bool tieneFechaVencimiento)//ESTO NOSE USA DEBERIA BORRARLO
        {
            //TO DO
            //agregar a ventdaDetalle, DetalleVentaLoteId para guardar el lote del que se descontó el stock, asi en caso de cancelaciones o devoluciones.

            //recibir la cantidad a restaurar, el productoId y el loteId del que se descontó el stock, para poder restaurar el stock del lote correcto.

            var context = new GestorContextDBFactory().CreateDbContext(null);

            foreach (var id in loteId)
            {
                var lote = context.Lotes.FirstOrDefault(l => l.LoteId == id);
                if (lote != null)
                {
                    lote.StockActual += cantidadARestaurar;
                }
            }
            
            context.SaveChanges();
        }

        public void ControlarVencimientosLotes()
        {
            //se podria usar al inciar el sistema para controlar los vencimientos y actualizar ventana principal o enviar notificaciones,
            //ademas de actualizar el estado de los lotes vencidos.
        }

        public void ActualizarStockEnProductoConLotes(long productoId, GestorContextDB context, decimal? stockLoteParaAgregar = null)
        {
            var producto = context.Productos.FirstOrDefault(p => p.ProductoId == productoId);

            var totalLotes = context.Lotes
                .Where(l => l.IdProducto == productoId && l.EstaActivo && !l.EstaEliminado)
                .Sum(l => l.StockActual);

            producto.Stock = totalLotes;

            if (stockLoteParaAgregar.HasValue)
            {
                producto.Stock += stockLoteParaAgregar.Value;
            }

            _productoServicio.ModificarEstadoStockProductos(context);
        }

        public string GenerarNumeroLote()
        {
            using var context = new GestorContextDBFactory().CreateDbContext(null);

            // 1. Buscamos el número más alto que exista actualmente
            // Traemos solo los strings para no cargar toda la entidad en memoria
            var maxNumero = context.Lotes
                .AsNoTracking()
                .Select(l => l.NumeroLote)
                .AsEnumerable() // Pasamos a memoria para poder manipular el string con seguridad
                .Select(n => {
                    // Quitamos el prefijo "LOTE-" y tratamos de convertir el resto a número
                    int.TryParse(n.Replace("LOTE-", ""), out int num);
                    return num;
                })
                .DefaultIfEmpty(0) // Si la tabla está vacía, empezamos en 0
                .Max();

            // 2. El siguiente es el máximo + 1
            int siguienteNumero = maxNumero + 1;

            // 3. Formateamos con ceros a la izquierda (ej: LOTE-0005)
            return $"LOTE-{siguienteNumero:0000}";
        }

        public AccesoDatos.Entidades.Lote ObtenerLoteFefoLifo(long productoId, bool tieneFechaVencimiento, GestorContextDB context)
        {
            if (tieneFechaVencimiento)
            {
                // FEFO (First Expired, First Out) para asegurar que se utilicen primero los lotes que están más próximos a vencer. 

                //TODO: mejorar llamada a db para que no traiga todos los lotes a memoria y luego ordene, sino que ordene y filtre en la consulta a la db
                var loteFefo = context.Lotes
                .Where(l => l.EstaActivo && !l.EstaVencido && l.StockActual > 0)
                .OrderBy(l => l.FechaVencimiento)
                .FirstOrDefault(l => l.IdProducto == productoId);

                //TODO: validar que no sea null
                return loteFefo;
            }
            else
            {
                // LIFO (Last In, First Out - Último en Entrar, Primero en Salir)

                //TODO: mejorar llamada a db para que no traiga todos los lotes a memoria y luego ordene, sino que ordene y filtre en la consulta a la db
                var loteLifo = context.Lotes
                .Where(l => l.EstaActivo && l.FechaVencimiento == null && l.StockActual > 0)
                .OrderBy(l => l.FechaAlta)
                .FirstOrDefault(l => l.IdProducto == productoId);

                //TODO: validar que no sea null

                return loteLifo;
            }
        }

        public List<LoteDTO> ObtenerLotesPorVencer(int diasHaciaAdelante)
        {
            using (var context = new GestorContextDBFactory().CreateDbContext(null))
            {
                DateTime hoy = DateTime.Now;
                // Sumamos los días para mirar hacia el futuro (ej: hoy + 7 días)
                DateTime fechaLimite = hoy.AddDays(diasHaciaAdelante);

                return context.Lotes
                    .Where(x => x.FechaVencimiento >= hoy
                             && x.FechaVencimiento <= fechaLimite // Ventana de tiempo hacia el futuro
                             && x.EstaActivo
                             && !x.EstaEliminado)
                    .Select(x => new LoteDTO
                    {
                        Id = x.LoteId,
                        IdProducto = x.IdProducto,
                        StockInicial = x.StockIncial,
                        StockActual = x.StockActual,
                        NumeroLote = x.NumeroLote,
                        Descripcion = x.Descripcion,
                        FechaAlta = x.FechaAlta,
                        FechaVencimiento = x.FechaVencimiento,
                        EstaVencido = x.EstaVencido,
                        EstaActivo = x.EstaActivo,
                        NombreProducto = x.Producto.Descripcion
                    })
                    .ToList();
            }
        }
    }
}
