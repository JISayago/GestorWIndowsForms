using Presentacion.Core.Articulo.Marca;
using Presentacion.Core.Categoria;
using Presentacion.Core.Cliente;
using Presentacion.Core.CustomPdf;
using Presentacion.Core.Empleado;
using Presentacion.Core.Empleado.Rol;
using Presentacion.Core.Herramientas;
using Presentacion.Core.Movimiento;
using Presentacion.Core.Oferta;
using Presentacion.Core.Producto;
using Presentacion.Core.Producto.Lote;
using Presentacion.Core.Producto.Rubro;
using Presentacion.Core.TipoPago;
using Presentacion.Core.Venta;
using Presentacion.Core.Administracion.Configuracion;
using Presentacion.FBase.Helpers;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Presentacion.Core.Administracion.GraficosEstadisticas;

namespace Presentacion.Core.Administracion
{
    public partial class FAdministracion : FBase.FBase
    {
        private readonly long _logeadoId;

        // Formularios que se alojarán dentro de las pestañas.
        private FConfiguracion? _vistaConfiguracion;
        private FEstadisticas? _vistaEstadisticas;

        // Navegación de administración.
        private TabControl? _tabAdministracion;
        private TabPage? _tabPaginaConfiguracion;
        private TabPage? _tabPaginaEstadisticas;
        private Panel? _pnlHostFormularioConfiguracion;

        public FAdministracion(long logeadoId)
        {
            InitializeComponent();

            _logeadoId = logeadoId;

            ConfigurarDistribucionPrincipal();

            DibujarBotones();

            // Ventana maximizada, sin bordes ni botones de cierre.
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            MaximizeBox = false;
            MinimizeBox = false;
            ControlBox = false;
        }
        private void ConfigurarDistribucionPrincipal()
        {
            tlpContenidoPrincipal.SuspendLayout();

            try
            {
                // Quitamos temporalmente el panel lateral del contenedor principal.
                // Lo volveremos a incorporar dentro de la pestaña Configuración.
                tlpContenidoPrincipal.Controls.Remove(pnlDatosNegocio);

                // El panel principal ahora ocupa todo el ancho.
                tlpContenidoPrincipal.ColumnCount = 1;
                tlpContenidoPrincipal.ColumnStyles.Clear();

                tlpContenidoPrincipal.ColumnStyles.Add(
                    new ColumnStyle(SizeType.Percent, 100F));

                pnlConfiguracion.Dock = DockStyle.Fill;
                pnlConfiguracion.Margin = Padding.Empty;

                tlpContenidoPrincipal.SetCellPosition(
                    pnlConfiguracion,
                    new TableLayoutPanelCellPosition(0, 0));
            }
            finally
            {
                tlpContenidoPrincipal.ResumeLayout(true);
            }
        }
        private void FAdministracion_Load(object sender, EventArgs e)
        {
            InicializarPestanas();
        }
        private void InicializarPestanas()
        {
            if (_tabAdministracion != null)
                return;

            _tabPaginaConfiguracion = new TabPage("CONFIGURACIÓN")
            {
                BackColor = TemaSistema.Fondo,
                Padding = Padding.Empty
            };

            _tabPaginaEstadisticas = new TabPage("ESTADÍSTICAS")
            {
                BackColor = TemaSistema.Fondo,
                Padding = Padding.Empty
            };

            _tabAdministracion = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
                SizeMode = TabSizeMode.Fixed,
                DrawMode = TabDrawMode.OwnerDrawFixed,
                ItemSize = new Size(170, 38),
                Padding = new Point(12, 6)
            };

            _tabAdministracion.DrawItem += TabAdministracion_DrawItem;

            _tabAdministracion.TabPages.Add(_tabPaginaConfiguracion);
            _tabAdministracion.TabPages.Add(_tabPaginaEstadisticas);

            _tabAdministracion.SelectedIndexChanged +=
                TabAdministracion_SelectedIndexChanged;

            // -------------------------------------------------
            // DISTRIBUCIÓN DE LA PESTAÑA CONFIGURACIÓN
            // -------------------------------------------------

            var tlpConfiguracion = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = TemaSistema.Fondo
            };

            tlpConfiguracion.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 73F));

            tlpConfiguracion.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 27F));

            tlpConfiguracion.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100F));

            // Contenedor izquierdo de FConfiguracion.
            _pnlHostFormularioConfiguracion = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(18),
                Margin = new Padding(0, 0, 18, 0)
            };

            // Recuperamos el panel original de datos del negocio.
            pnlDatosNegocio.Dock = DockStyle.Fill;
            pnlDatosNegocio.Margin = new Padding(8, 0, 0, 0);

            tlpConfiguracion.Controls.Add(
                _pnlHostFormularioConfiguracion, 0, 0);

            tlpConfiguracion.Controls.Add(
                pnlDatosNegocio, 1, 0);

            _tabPaginaConfiguracion.Controls.Add(tlpConfiguracion);

            // -------------------------------------------------
            // PESTAÑA ESTADÍSTICAS
            // -------------------------------------------------
            // No agregamos el panel de datos del negocio.
            // FEstadisticas ocupará todo el espacio disponible.

            // Incorporamos el TabControl al panel principal.
            pnlConfiguracion.Controls.Clear();
            pnlConfiguracion.Padding = Padding.Empty;
            pnlConfiguracion.Controls.Add(_tabAdministracion);

            _tabAdministracion.SelectedTab = _tabPaginaConfiguracion;

            MostrarConfiguracion();
        }
        private void TabAdministracion_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (_tabAdministracion == null)
                return;

            bool seleccionada = e.Index == _tabAdministracion.SelectedIndex;

            Color fondo = seleccionada
                ? TemaSistema.Seleccion
                : TemaSistema.Fondo;

            Color texto = seleccionada
                ? Color.Black
                : Color.FromArgb(70, 65, 80);

            using (SolidBrush pincel = new SolidBrush(fondo))
            using (SolidBrush pincelTexto = new SolidBrush(texto))
            {
                e.Graphics.FillRectangle(pincel, e.Bounds);

                TextRenderer.DrawText(
                    e.Graphics,
                    _tabAdministracion.TabPages[e.Index].Text,
                    _tabAdministracion.Font,
                    e.Bounds,
                    texto,
                    TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.VerticalCenter);
            }
        }
        private static void PrepararFormularioEmbebido(Form formulario)
        {
            formulario.TopLevel = false;
            formulario.FormBorderStyle = FormBorderStyle.None;
            formulario.WindowState = FormWindowState.Normal;
            formulario.ShowInTaskbar = false;
            formulario.Dock = DockStyle.Fill;
            formulario.Margin = Padding.Empty;
        }
        private void MostrarConfiguracion()
        {
            if (_pnlHostFormularioConfiguracion == null)
                return;

            if (_vistaConfiguracion == null ||
                _vistaConfiguracion.IsDisposed)
            {
                _vistaConfiguracion = new FConfiguracion();

                _vistaConfiguracion.PrepararComoContenidoEmbebido();

                PrepararFormularioEmbebido(_vistaConfiguracion);
            }

            if (_vistaConfiguracion.Parent != _pnlHostFormularioConfiguracion)
            {
                _vistaConfiguracion.Parent?.Controls.Remove(_vistaConfiguracion);

                _pnlHostFormularioConfiguracion.Controls.Add(
                    _vistaConfiguracion);
            }

            if (!_vistaConfiguracion.Visible)
                _vistaConfiguracion.Show();

            _vistaConfiguracion.BringToFront();
        }
        private void MostrarEstadisticas()
        {
            if (_tabPaginaEstadisticas == null)
                return;

            if (_vistaEstadisticas == null ||
                _vistaEstadisticas.IsDisposed)
            {
                _vistaEstadisticas = new FEstadisticas();

                PrepararFormularioEmbebido(_vistaEstadisticas);
            }

            if (_vistaEstadisticas.Parent != _tabPaginaEstadisticas)
            {
                _vistaEstadisticas.Parent?.Controls.Remove(_vistaEstadisticas);

                _tabPaginaEstadisticas.Controls.Add(_vistaEstadisticas);
            }

            if (!_vistaEstadisticas.Visible)
                _vistaEstadisticas.Show();

            _vistaEstadisticas.BringToFront();
        }
        private void TabAdministracion_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_tabAdministracion == null)
                return;

            if (_tabAdministracion.SelectedTab == _tabPaginaConfiguracion)
            {
                MostrarConfiguracion();
            }
            else if (_tabAdministracion.SelectedTab == _tabPaginaEstadisticas)
            {
                MostrarEstadisticas();
            }
        }
        // Navegación de los módulos administrativos.
        private void btnVolver_Click(object sender, EventArgs e)
        {
            if (_vistaConfiguracion != null &&
                !_vistaConfiguracion.IsDisposed &&
                !_vistaConfiguracion.PuedeCerrar())
            {
                return;
            }

            Close();
        }
        private void sTOCKToolStripMenuItem_Click(object sender, EventArgs e) => new FProductoConsulta().Show();
        private void mARCASToolStripMenuItem_Click(object sender, EventArgs e) => new FMarcaConsulta(false).Show();
        private void cATEGORIASToolStripMenuItem_Click(object sender, EventArgs e) => new FCategoriaConsulta(false).Show();
        private void rUBROSToolStripMenuItem_Click(object sender, EventArgs e) => new FRubroConsulta(false).Show();
        private void lISTADOEMPLEADOSToolStripMenuItem_Click(object sender, EventArgs e) => new FEmpleadoConsulta(_logeadoId).Show();
        private void lISTADOCLIENTESToolStripMenuItem_Click(object sender, EventArgs e) => new FClienteConsulta().Show();
        private void cUENTASCORRIENTESToolStripMenuItem_Click(object sender, EventArgs e) => new global::Presentacion.Core.CuentaCorriente.FCuentaCorrienteConsulta().Show();
        private void lISTADOOFERTASToolStripMenuItem_Click(object sender, EventArgs e) => new FOfertaConsulta().Show();
        private void lOTESToolStripMenuItem_Click(object sender, EventArgs e) => new FLoteConsulta().Show();
        private ContextMenuStrip? _menuMovimientos;

        private void btnMovimientos_Click(object sender, EventArgs e)
        {
            // Se arma una sola vez y se reutiliza en los clicks siguientes.
            if (_menuMovimientos == null)
            {
                var menu = new ContextMenuStrip();
                menu.Items.Add("Libro contable", null, (s, a) => new FMovimientoLibroContable().Show());
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Movimientos de efectivo", null, (s, a) => new FMovimientoLibroCaja().Show());
                menu.Items.Add("Cuentas corrientes", null, (s, a) => new FMovimientoCuentaCorrienteConsulta().Show());
                menu.Items.Add("Gastos", null, (s, a) => new FMovimientoGastoConsulta().Show());

                // Mismo estilo que la barra de menú (fondo oscuro, texto crema, hover lila)
                FBase.Helpers.EstiloMenuContextual.Aplicar(menu);

                _menuMovimientos = menu;
            }

            var boton = sender as Control;
            if (boton != null)
            {
                // El desplegable nunca es más angosto que el botón que lo abre.
                _menuMovimientos.MinimumSize = new Size(boton.Width, 0);
                _menuMovimientos.Show(boton, new Point(0, boton.Height));
            }
            else
                _menuMovimientos.Show(Control.MousePosition);
        }
        private void tIPOPAGOToolStripMenuItem_Click(object sender, EventArgs e) => new FTipoPagoConsulta().Show();
        private void rOLESToolStripMenuItem_Click(object sender, EventArgs e) => new FRolConsulta().Show();
        private void nUEVAOFERTAToolStripMenuItem_Click(object sender, EventArgs e) => new FOfertaABM().ShowDialog();
        private void btnGasto_Click(object sender, EventArgs e) => new Gasto.FGastoConsulta(_logeadoId).Show();
        private void historialToolStripMenuItem_Click(object sender, EventArgs e) => new FVentaConsulta().Show();
        private void historialVentasLibresToolStripMenuItem_Click(object sender, EventArgs e) => new FVentaLibreConsulta().Show();
        private void nuevaVentaLibreToolStripMenuItem_Click(object sender, EventArgs e) => new FVentaLibre(_logeadoId).Show();

        //private void MostrarConfiguracion()
        //{
        //    if (_formularioConfiguracion == null ||
        //        _formularioConfiguracion.IsDisposed)
        //    {
        //        _formularioConfiguracion = new FConfiguracion();

        //        _formularioConfiguracion.PrepararComoContenidoEmbebido();

        //        _formularioConfiguracion.TopLevel = false;
        //        _formularioConfiguracion.Dock = DockStyle.Fill;
        //        _formularioConfiguracion.Margin = Padding.Empty;
        //    }

        //    if (_formularioConfiguracion.Parent != pnlConfiguracion)
        //    {
        //        pnlConfiguracion.Controls.Clear();
        //        pnlConfiguracion.Controls.Add(_formularioConfiguracion);
        //    }

        //    _formularioConfiguracion.Show();
        //    _formularioConfiguracion.BringToFront();
        //}

        /// <summary>
        /// Abre el visor de comprobantes PDF almacenados localmente.
        /// </summary>
        private void btnComprobantes_Click(object sender, EventArgs e)
        {
            string programDataPath = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string carpeta = Path.Combine(programDataPath, "Stockeate", "ComprobantesPdf");

            if (!Directory.Exists(carpeta))
            {
                Informar("La carpeta de comprobantes todavía no existe.", "Comprobantes");
                return;
            }

            using OpenFileDialog dialog = new OpenFileDialog
            {
                InitialDirectory = carpeta,
                Filter = "Archivos PDF (*.pdf)|*.pdf",
                Title = "Seleccionar comprobante"
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                using FVisorPDF visor = new FVisorPDF(dialog.FileName);
                visor.ShowDialog();
            }
        }

        private void DibujarBotones()
        {
            ConfigurarBoton(btnVolver, Constantes.Imagenes.ImgVolver);
            ConfigurarBoton(btnGasto, Constantes.Imagenes.ImgGasto);
            ConfigurarBoton(btnMovimientos, Constantes.Imagenes.ImgMovimiento);
            ConfigurarBoton(btnComprobantes, Constantes.Imagenes.ImgComprobante);
            ConfigurarBoton(btnEstadisticas, Constantes.Imagenes.ImgEstadisticas);
        }

        private static void ConfigurarBoton(Button boton, Image imagen)
        {
            const int anchoImagen = 24;
            const int altoImagen = 24;
            const int margenImagenTexto = 6;

            var imagenConMargen = new Bitmap(
                anchoImagen,
                altoImagen + margenImagenTexto,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);

            using (Graphics g = Graphics.FromImage(imagenConMargen))
            {
                g.Clear(Color.Transparent);

                // Ajustar la imagen manteniendo sus proporciones.
                float escala = Math.Min(
                    (float)anchoImagen / imagen.Width,
                    (float)altoImagen / imagen.Height);

                int ancho = (int)(imagen.Width * escala);
                int alto = (int)(imagen.Height * escala);

                int x = (anchoImagen - ancho) / 2;
                int y = (altoImagen - alto) / 2;

                g.DrawImage(imagen, x, y, ancho, alto);
            }

            boton.Image = imagenConMargen;
            boton.ImageAlign = ContentAlignment.TopCenter;
            boton.TextImageRelation = TextImageRelation.ImageAboveText;
            boton.Padding = new Padding(0, 10, 0, 0);

            boton.Disposed += (s, e) => imagenConMargen.Dispose();
        }

        private void modificarPDFToolStripMenuItem_Click(object sender, EventArgs e)
        {
            new CustomPdf.FCustomPdf().Show();
        }

        private void acccesoToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (_tabAdministracion != null &&
                _tabPaginaConfiguracion != null)
            {
                _tabAdministracion.SelectedTab = _tabPaginaConfiguracion;
            }
        }

        /// <summary>
        /// Aloja FConfiguracion dentro del panel central de administración.
        /// </summary>
        private void IntegrarConfiguracion()
        {
            if (_vistaConfiguracion != null && !_vistaConfiguracion.IsDisposed)
            {
                if (_vistaConfiguracion.Parent != pnlConfiguracion)
                {
                    _vistaConfiguracion.Parent?.Controls.Remove(_vistaConfiguracion);
                    pnlConfiguracion.Controls.Add(_vistaConfiguracion);
                }

                _vistaConfiguracion.BringToFront();
                return;
            }

            pnlConfiguracion.SuspendLayout();
            try
            {
                pnlConfiguracion.Controls.Clear();
                pnlConfiguracion.BackColor = TemaSistema.Fondo;

                _vistaConfiguracion = new FConfiguracion();

                _vistaConfiguracion.PrepararComoContenidoEmbebido();

                // Reafirmar el modo embebido antes de agregarlo al panel.
                _vistaConfiguracion.TopLevel = false;
                _vistaConfiguracion.FormBorderStyle = FormBorderStyle.None;
                _vistaConfiguracion.WindowState = FormWindowState.Normal;
                _vistaConfiguracion.ShowInTaskbar = false;
                _vistaConfiguracion.Dock = DockStyle.Fill;

                pnlConfiguracion.Controls.Add(_vistaConfiguracion);

                _vistaConfiguracion.Show();
                _vistaConfiguracion.BringToFront();
            }
            finally
            {
                pnlConfiguracion.ResumeLayout(true);
            }
        }

        private void btnEstadisticas_Click(object sender, EventArgs e)
        {
            if (_tabAdministracion != null &&
                _tabPaginaEstadisticas != null)
            {
                _tabAdministracion.SelectedTab = _tabPaginaEstadisticas;
            }
        }
    }
}
