using Presentacion.Core.Presentacion.Core.Helpers;
using Servicios.Helpers.Movimiento;
using Servicios.Helpers.Sistema.FiltrosConsulta;
using Servicios.LogicaNegocio.Movimiento;
using Servicios.LogicaNegocio.Movimiento.DTO;
using System.Collections.Generic;

namespace Presentacion.Core.Movimiento
{
    /// <summary>
    /// Movimientos: libro contable general. Muestra todo lo que se movió en el sistema (ventas, gastos,
    /// cuentas corrientes, caja), afecte o no al efectivo. Con "Solo efectivo" equivale a los movimientos de caja.
    /// </summary>
    public class FMovimientoGeneralConsulta : FMovimientoConsultaBase
    {
        public FMovimientoGeneralConsulta() : this(new MovimientoConsultaServicio())
        {
        }

        public FMovimientoGeneralConsulta(IMovimientoConsultaServicio consultaServicio) : base(consultaServicio)
        {
        }

        protected override string TextoTitular => "Movimientos";
        protected override string TextoLblCbx1 => "Origen";
        protected override string TextoLblCbx2 => "Tipo / Operación";
        protected override string TextoLblCbx3 => "Medio de pago";
        protected override bool MostrarColumnaCaja => true;
        protected override string TextoCheckHistorial => "Ver todo el historial";

        protected override void ConfigurarFiltrosEspecificos()
        {
            var origenes = new List<OpcionFiltro>
            {
                OpcionTodos(),
                OpcionOrigen("Ventas", TipoEntidadMovimiento.Venta),
                OpcionOrigen("Ventas libres", TipoEntidadMovimiento.VentaLibre),
                OpcionOrigen("Gastos", TipoEntidadMovimiento.Gasto),
                OpcionOrigen("Cuentas corrientes", TipoEntidadMovimiento.CuentaCorriente),
                OpcionOrigen("Caja (agregado de saldo)", TipoEntidadMovimiento.Caja)
            };

            ActivarCombo(cbx1, lblcbx1, origenes, "Texto", "Valor", "Origen");

            var tipos = new List<OpcionFiltro>
            {
                OpcionTodos(),
                new OpcionFiltro { Texto = "Ingresos", Valor = "TM_" + (int)TipoMovimiento.Ingreso },
                new OpcionFiltro { Texto = "Egresos", Valor = "TM_" + (int)TipoMovimiento.Egreso },
                OpcionOperacion(Operacion.Cobro),
                OpcionOperacion(Operacion.Reversa),
                OpcionOperacion(Operacion.CargaSaldo),
                OpcionOperacion(Operacion.CargoCuentaCorriente),
                OpcionOperacion(Operacion.CreditoCuentaCorriente),
                OpcionOperacion(Operacion.PagoGasto),
                OpcionOperacion(Operacion.AgregadoSaldoCaja)
            };

            ActivarCombo(cbx2, lblcbx2, tipos, "Texto", "Valor", "Tipo / Operación");
            ActivarCombo(cbx3, lblcbx3, OpcionesMedioDePago(incluirCuentaCorriente: true), "Texto", "Valor", "Medio de pago");

            cbx1.SelectedIndex = 0;
            cbx2.SelectedIndex = 0;
            cbx3.SelectedIndex = 0;

            ActivarCheck(chkBool2, "Solo efectivo (afecta caja)");
        }

        private static OpcionFiltro OpcionOrigen(string texto, TipoEntidadMovimiento tipo) =>
            new OpcionFiltro { Texto = texto, Valor = ((int)tipo).ToString() };

        protected override void AplicarFiltrosEspecificos(FiltroConsulta origen, FiltroMovimientos destino)
        {
            destino.TipoEntidad = ComoInt(origen.Filtro1);
            AplicarTipoUOperacion(origen.Filtro2, destino);
            destino.TipoPago = ComoInt(origen.Filtro3);

            if (origen.Bool2)
                destino.AfectaCaja = true;
        }

        protected override ResultadoMovimientos Consultar(FiltroMovimientos filtro) =>
            _consultaServicio.ConsultarMovimientos(filtro);
    }
}
