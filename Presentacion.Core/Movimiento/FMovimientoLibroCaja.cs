using Presentacion.Core.Presentacion.Core.Helpers;
using Presentacion.FBase.Helpers;
using Servicios.Helpers.Movimiento;
using Servicios.Helpers.Sistema.FiltrosConsulta;
using Servicios.LogicaNegocio.Movimiento;
using Servicios.LogicaNegocio.Movimiento.DTO;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Presentacion.Core.Movimiento
{
    /// <summary>
    /// Movimientos de efectivo (antes "Libro de caja"): todo lo que entró y salió de una caja,
    /// con el saldo después de cada movimiento. El combo de cajas se acota con el filtro de fechas.
    /// </summary>
    public class FMovimientoLibroCaja : FMovimientoConsultaBase
    {
        private long? _cajaInicialId;
        private bool _cargandoCajas;

        public FMovimientoLibroCaja() : this(null)
        {
        }

        /// <param name="cajaId">Caja a mostrar al abrir; sin valor se muestra la más reciente.</param>
        public FMovimientoLibroCaja(long? cajaId) : this(new MovimientoConsultaServicio(), cajaId)
        {
        }

        public FMovimientoLibroCaja(IMovimientoConsultaServicio consultaServicio, long? cajaId)
            : base(consultaServicio)
        {
            _cajaInicialId = cajaId;

            if (cajaId.HasValue)
                BusquedaInicial = new BusquedaInicialConsulta { Filtro1 = cajaId.Value.ToString() };
        }

        protected override string TextoTitular => "Movimientos de efectivo";
        protected override string TextoLblCbx1 => "Caja";
        protected override string TextoLblCbx2 => "Tipo / Operación";
        protected override string TextoLblCbx3 => "Medio de pago";
        protected override bool MostrarColumnaCaja => true;
        protected override string TextoCheckHistorial => "Ver todo el historial (todas las cajas)";

        protected override void ConfigurarFiltrosEspecificos()
        {
            CargarComboCajas(seleccionPrevia: _cajaInicialId?.ToString());

            var tipos = new List<OpcionFiltro>
            {
                OpcionTodos(),
                new OpcionFiltro { Texto = "Ingresos", Valor = "TM_" + (int)TipoMovimiento.Ingreso },
                new OpcionFiltro { Texto = "Egresos", Valor = "TM_" + (int)TipoMovimiento.Egreso },
                OpcionOperacion(Operacion.Cobro),
                OpcionOperacion(Operacion.Reversa),
                OpcionOperacion(Operacion.CargaSaldo),
                OpcionOperacion(Operacion.PagoGasto),
                OpcionOperacion(Operacion.AgregadoSaldoCaja)
            };

            ActivarCombo(cbx2, lblcbx2, tipos, "Texto", "Valor", "Tipo / Operación");
            ActivarCombo(cbx3, lblcbx3, OpcionesMedioDePago(incluirCuentaCorriente: false), "Texto", "Valor", "Medio de pago");

            cbx2.SelectedIndex = 0;
            cbx3.SelectedIndex = 0;

            // El rango de fechas también acota qué cajas aparecen en el combo.
            dtpDesde.ValueChanged += (_, __) => RecargarCajasPorFechas();
            dtpHasta.ValueChanged += (_, __) => RecargarCajasPorFechas();
            chkUsarFecha.CheckedChanged += (_, __) => RecargarCajasPorFechas();
            chkUsarRango.CheckedChanged += (_, __) => RecargarCajasPorFechas();
        }

        protected override void ActivarRecargaCmbPorFechas() => RecargarCajasPorFechas();

        // ---- Combo de cajas ----------------------------------------------------------------

        /// <summary>Arma el combo con las cajas que corresponden al rango de fechas elegido (o las más recientes).</summary>
        private void CargarComboCajas(string? seleccionPrevia)
        {
            var desde = ObtenerFechaDesdeUI();
            var hasta = ObtenerFechaHastaUI();
            bool hayRango = desde.HasValue || hasta.HasValue;

            var cajas = new List<OpcionFiltro> { OpcionTodos("Todas las cajas") };
            cajas.AddRange(_consultaServicio
                .ObtenerCajasParaFiltro(desde, hasta, _cajaInicialId)
                .Select(c => new OpcionFiltro { Texto = c.Texto, Valor = c.Id.ToString() }));

            _cargandoCajas = true;
            try
            {
                ActivarCombo(cbx1, lblcbx1, cajas, "Texto", "Valor", "Caja");

                if (!string.IsNullOrEmpty(seleccionPrevia) && cajas.Any(c => c.Valor?.ToString() == seleccionPrevia))
                    cbx1.SelectedValue = seleccionPrevia;
                else
                    // Con rango: todas las cajas del rango. Sin rango: la caja más reciente (normalmente la abierta).
                    cbx1.SelectedIndex = !hayRango && cajas.Count > 1 ? 1 : 0;
            }
            finally
            {
                _cargandoCajas = false;
            }
        }

        private void RecargarCajasPorFechas()
        {
            if (_cargandoCajas || cbx1 == null || !cbx1.Enabled)
                return;

            var anterior = cbx1.SelectedValue?.ToString();

            CargarComboCajas(anterior);

            // Si la caja que estaba elegida quedó fuera del rango, el contenido de la grilla cambió: se refresca.
            if (!string.Equals(anterior, cbx1.SelectedValue?.ToString(), StringComparison.Ordinal))
            {
                paginaActual = 1;
                RefrescarGrilla();
            }
        }

        protected override void AplicarFiltrosEspecificos(FiltroConsulta origen, FiltroMovimientos destino)
        {
            destino.CajaId = ComoLong(origen.Filtro1);
            AplicarTipoUOperacion(origen.Filtro2, destino);
            destino.TipoPago = ComoInt(origen.Filtro3);
        }

        protected override ResultadoMovimientos Consultar(FiltroMovimientos filtro) =>
            _consultaServicio.ConsultarLibroCaja(filtro);
    }
}
