using Presentacion.Core.Movimiento;
using Presentacion.Core.Presentacion.Core.Helpers;
using Presentacion.FBase;
using Presentacion.FBase.Helpers;
using Presentacion.FormulariosBase.Helpers;
using Servicios.Helpers.Cliente.CtaCte;
using Servicios.Helpers.Producto;
using Servicios.Helpers.Sistema.FiltrosConsulta;
using Servicios.LogicaNegocio.CuentaCorriente;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Presentacion.Core.CuentaCorriente
{
    /// <summary>
    /// Consulta de cuentas corrientes: listado con titular, saldo, límite, vencimiento y estado.
    /// Desde acá se abre la cuenta (detalle / modificación) y sus movimientos.
    /// </summary>
    public class FCuentaCorrienteConsulta : FBaseConsulta
    {
        private readonly ICuentaCorrienteServicio _cuentaCorrienteServicio;

        public FCuentaCorrienteConsulta() : this(new CuentaCorrienteServicio())
        {
        }

        public FCuentaCorrienteConsulta(ICuentaCorrienteServicio cuentaCorrienteServicio)
        {
            _cuentaCorrienteServicio = cuentaCorrienteServicio;
        }

        // ---- Textos ------------------------------------------------------------------------

        protected override string TextoTitular => "Cuentas corrientes";
        protected override string TextoLblBuscar => "Buscar por titular:";
        protected override string TextoLblCbx2 => "Estado";
        protected override string TextoLblCbx3 => "Fecha";

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Text = TextoTitular;
        }

        /// <summary>El buscador siempre busca por titular: el label no debe cambiar con los combos.</summary>
        protected override void ActualizarLabelBusqueda()
        {
        }

        // ---- Filtros -----------------------------------------------------------------------

        protected override bool EsModoSoloLectura(FiltroConsulta filtro) => true;

        protected override void ConfigurarFiltrosUI()
        {
            base.ConfigurarFiltrosUI();

            ActivarFiltroFechas("Filtrar por fecha");
            ActivarCheck(chkBool1, "Mostrar eliminadas");
            ActivarCheck(chkBool2, "Histórico (todas)");

            var estados = new List<OpcionFiltro>
            {
                new OpcionFiltro { Texto = "Todos", Valor = "" },
                new OpcionFiltro { Texto = "Activa", Valor = ((int)EstadoCuentaCorriente.Activa).ToString() },
                new OpcionFiltro { Texto = "Vencida", Valor = ((int)EstadoCuentaCorriente.Suspendida).ToString() },
                new OpcionFiltro { Texto = "Cerrada", Valor = ((int)EstadoCuentaCorriente.Cerrada).ToString() }
            };

            var fechas = new List<OpcionFiltro>
            {
                new OpcionFiltro { Texto = "Todos", Valor = "" },
                new OpcionFiltro { Texto = "Fecha de vencimiento", Valor = "vto" }
            };

            ActivarCombo(cbx2, lblcbx2, estados, "Texto", "Valor", "Estado");
            ActivarCombo(cbx3, lblcbx3, fechas, "Texto", "Valor", "Fecha");

            cbx2.SelectedIndex = 0;
            cbx3.SelectedIndex = 0;
        }

        // "Eliminadas" e "Histórico" son excluyentes (igual que en gastos y clientes).
        protected override void AccionCheck1()
        {
            if (!chkBool1.Checked)
                return;

            _actualizandoFiltros = true;
            chkBool2.Checked = false;
            _actualizandoFiltros = false;
        }

        protected override void AccionCheck2()
        {
            if (!chkBool2.Checked)
                return;

            _actualizandoFiltros = true;
            chkBool1.Checked = false;
            _actualizandoFiltros = false;
        }

        protected override void ActivarRecargaCmbPorFechas()
        {
            // Al usar fechas, se filtra por vencimiento (es la única fecha que ofrece la consulta).
            cbx3.SelectedIndex = 1;
            RefrescarGrilla();
        }

        // ---- Datos -------------------------------------------------------------------------

        public override void ActualizarDatos(DataGridView dgv, FiltroConsulta filtros)
        {
            base.ActualizarDatos(dgv, filtros);

            var resultado = _cuentaCorrienteServicio.ObtenerCuentaCorrientes(filtros);

            dgv.DataSource = resultado.Items;

            ResetearGrilla(dgv);

            ActualizarPaginacionUI(new DatosPaginacion
            {
                PaginaActual = resultado.Page,
                PageSize = resultado.PageSize,
                CantidadRegistros = resultado.TotalRegistros
            });
        }

        // ---- Grilla ------------------------------------------------------------------------

        public override void ResetearGrilla(DataGridView grilla)
        {
            base.ResetearGrilla(grilla); // oculta todo; abajo se muestra lo que corresponde

            grilla.ReadOnly = true;

            if (grilla.Columns.Count == 0)
                return;

            grilla.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            if (grilla.Columns.Contains("CuentaCorrienteId"))
                grilla.Columns["CuentaCorrienteId"].Name = "Id"; // FBaseConsulta toma la selección de la columna "Id"

            int orden = 0;

            Mostrar(grilla, "NombreCuentaCorriente", "Titular", 260, 180, ref orden);
            Mostrar(grilla, "EstadoDescripcionCtaCte", "Estado", 90, 85, ref orden);
            Mostrar(grilla, "Saldo", "Saldo", 120, 110, ref orden, "C2", derecha: true);
            Mostrar(grilla, "LimiteDeuda", "Límite de deuda", 120, 110, ref orden, "C2", derecha: true);
            Mostrar(grilla, "FechaVencimiento", "Vencimiento", 110, 100, ref orden, "dd/MM/yyyy");
            Mostrar(grilla, "FechaCreacion", "Creada", 110, 100, ref orden, "dd/MM/yyyy");

            grilla.CellFormatting -= Grilla_CellFormatting;
            grilla.CellFormatting += Grilla_CellFormatting;
        }

        private static void Mostrar(
            DataGridView grilla, string nombre, string titulo, float peso, int minimo, ref int orden,
            string? formato = null, bool derecha = false)
        {
            if (!grilla.Columns.Contains(nombre))
                return;

            var col = grilla.Columns[nombre];

            col.Visible = true;
            col.HeaderText = titulo;
            col.FillWeight = peso;
            col.MinimumWidth = minimo;
            col.DisplayIndex = orden++;

            if (formato != null)
                col.DefaultCellStyle.Format = formato;

            if (derecha)
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        private void Grilla_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (sender is not DataGridView grilla || e.RowIndex < 0 || e.Value == null)
                return;

            var nombre = grilla.Columns[e.ColumnIndex].Name;

            // Saldo negativo = la cuenta debe: rojo. Saldo a favor: verde.
            if (nombre == "Saldo" && e.Value is decimal saldo)
            {
                e.CellStyle.ForeColor = saldo < 0 ? Color.Firebrick : Color.SeaGreen;
                e.CellStyle.Font = new Font(grilla.Font, FontStyle.Bold);
                return;
            }

            // Cuentas sin límite de deuda activo: se aclara en vez de mostrar un monto sin sentido.
            if (nombre == "LimiteDeuda")
            {
                var activo = grilla.Rows[e.RowIndex].Cells["LimiteDeudaActivo"]?.Value;

                if (activo is bool b && !b)
                {
                    e.Value = "Sin límite";
                    e.FormattingApplied = true;
                }
            }
        }

        // ---- Acciones ----------------------------------------------------------------------

        protected override void ConfigurarAccionesPersonalizadas()
        {
            AgregarAccion("Ver cuenta", Constantes.Imagenes.ImgModificar, AbrirCuenta, true);
            AgregarAccion("Movimientos", Constantes.Imagenes.ImgMovimiento, VerMovimientos, true);
        }

        public override void EjecutarDobleClickFila(long? id) => AbrirCuenta(id);

        private void AbrirCuenta(long? id)
        {
            if (!id.HasValue)
            {
                Informar("Seleccione una cuenta corriente.", "Atención");
                return;
            }

            using var f = new FCuentaCorrienteABM(TipoOperacion.Modificar, null, id.Value);
            f.ShowDialog();

            // Activar / cerrar / reabrir / cargar saldo cambian la cuenta sin pasar por "Modificar":
            // se refresca siempre al volver, conservando los filtros.
            RefrescarGrilla();
        }

        private void VerMovimientos(long? id)
        {
            if (!id.HasValue)
            {
                Informar("Seleccione una cuenta corriente.", "Atención");
                return;
            }

            new FMovimientoCuentaCorrienteConsulta(id.Value).Show();
        }
    }
}
