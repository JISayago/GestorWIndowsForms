using Presentacion.Core.Presentacion.Core.Helpers;
using Servicios.Helpers.Movimiento;
using Servicios.Helpers.Sistema.FiltrosConsulta;
using Servicios.LogicaNegocio.Movimiento;
using Servicios.LogicaNegocio.Movimiento.DTO;
using System.Collections.Generic;

namespace Presentacion.Core.Movimiento
{
    /// <summary>
    /// Libro contable: todo lo que se movió en el sistema (ventas, gastos, cuentas corrientes, caja),
    /// afecte o no al efectivo. Con una caja elegida muestra todo lo registrado en esa caja (toda operación se registra con una caja abierta);
    /// con "Solo efectivo" equivale a los movimientos de efectivo.
    /// </summary>
    public class FMovimientoLibroContable : FMovimientoConsultaBase
    {
        public FMovimientoLibroContable() : this(new MovimientoConsultaServicio())
        {
        }

        public FMovimientoLibroContable(IMovimientoConsultaServicio consultaServicio) : base(consultaServicio)
        {
        }

        protected override string TextoTitular => "Libro contable";
        protected override string TextoLblCbx1 => "Caja";
        protected override string TextoLblCbx2 => "Origen";
        protected override string TextoLblCbx3 => "Tipo / Operación";
        protected override string TextoLblCbx4 => "Medio de pago";
        protected override bool MostrarColumnaCaja => true;
        protected override string TextoCheckHistorial => "Ver todo el historial";

        protected override void ConfigurarFiltrosEspecificos()
        {
            // Abre en "Todas las cajas"; el rango de fechas acota qué cajas se ofrecen.
            ActivarComboCajas(cbx1, lblcbx1, cajaInicialId: null, ultimaPorDefecto: false);

            var origenes = new List<OpcionFiltro>
            {
                OpcionTodos(),
                OpcionOrigen("Ventas", TipoEntidadMovimiento.Venta),
                OpcionOrigen("Ventas libres", TipoEntidadMovimiento.VentaLibre),
                OpcionOrigen("Gastos", TipoEntidadMovimiento.Gasto),
                OpcionOrigen("Cuentas corrientes", TipoEntidadMovimiento.CuentaCorriente),
                OpcionOrigen("Caja (agregado de saldo)", TipoEntidadMovimiento.Caja)
            };

            ActivarCombo(cbx2, lblcbx2, origenes, "Texto", "Valor", "Origen");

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

            ActivarCombo(cbx3, lblcbx3, tipos, "Texto", "Valor", "Tipo / Operación");
            ActivarCombo(cbx4, lblcbx4, OpcionesMedioDePago(incluirCuentaCorriente: true), "Texto", "Valor", "Medio de pago");

            cbx2.SelectedIndex = 0;
            cbx3.SelectedIndex = 0;
            cbx4.SelectedIndex = 0;

            ActivarCheck(chkBool2, "Solo efectivo (afecta caja)");
        }

        private static OpcionFiltro OpcionOrigen(string texto, TipoEntidadMovimiento tipo) =>
            new OpcionFiltro { Texto = texto, Valor = ((int)tipo).ToString() };

        protected override void AplicarFiltrosEspecificos(FiltroConsulta origen, FiltroMovimientos destino)
        {
            destino.CajaId = ComoLong(origen.Filtro1);
            destino.TipoEntidad = ComoInt(origen.Filtro2);
            AplicarTipoUOperacion(origen.Filtro3, destino);
            destino.TipoPago = ComoInt(origen.Filtro4);

            if (origen.Bool2)
                destino.AfectaCaja = true;
        }

        protected override ResultadoMovimientos Consultar(FiltroMovimientos filtro) =>
            _consultaServicio.ConsultarMovimientos(filtro);
    }
}
