using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using MASCOSHOP.DTO;
using System.Collections.Generic;
using MASCOSHOP.Business;
using Microsoft.IdentityModel.Tokens;
using MASCOSHOP.Enums;

namespace MASCOSHOP
{
    public partial class Principal : Form
    {
        private bool limpiandoCampos;

        public Principal()
        {
            InitializeComponent();
        }
        private void textBox2_TextChanged(object sender, EventArgs e)
        {

        }
        private void textBox1_TextChanged(object sender, EventArgs e)
        {
            InformarProducto();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
        }

        private void button1_Click(object sender, EventArgs e)
        {
            try
            {
                var intValidar = ValidarIdProducto();
                var decimalValidar = ValidarCantidad();
                if (RBCantidad.Checked == true)
                {
                    ProcesarVenta(intValidar, decimalValidar);
                }
                else if (RBPrecio.Checked == true)
                {
                    ProcesarVentaPrecio(intValidar, decimalValidar);
                }
                else if (RBAgregarProducto.Checked == true)
                {
                    AgregarProducto(intValidar, decimalValidar);
                }
                else if (RBCancelarVenta.Checked == true)
                {
                    CancelarVenta(intValidar, decimalValidar);
                }
            }
            catch (CancelacionInciertaException ex)
            {
                MessageBox.Show(this, ex.Message, "Verificar cancelación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex) when (RBCancelarVenta.Checked)
            {
                MessageBox.Show(this, ex.Message, "Cancelación no realizada", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex) when (RBAgregarProducto.Checked)
            {
                MessageBox.Show(this, ex.Message + "\nRevise el saldo antes de repetir la entrada.",
                    "Entrada de inventario sin confirmar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (InvalidOperationException ex)
            {
                MostrarError(ex.Message + " ¡ESTUPID@!");
            }
            catch (Exception ex)
            {
                // Errores inesperados (BD caídas, etc.)
                MostrarError("Error al procesar la venta:\n" + ex.Message);
            }
            finally
            {
                LimpiarCampos();
                textBox1.Select();
            }

        }
        private void button2_Click(object sender, EventArgs e)
        {
            try
            {
                var gestorVentas = new GestorVentas();
                var ventas = gestorVentas.ObtenerVentasPorFecha(DateTime.Today);
                textBox4.Text = ventas.Precio.ToString("C");
                var gestorAjustes = new GestorAjustes();
                var ajustes = gestorAjustes.ObtenerAjustesPorFecha(DateTime.Today);
                textBox6.Text = gestorVentas.ObtenerGananciaTotal(ventas, ajustes).ToString("C");
                var gestorCompras = new GestorCompras();
                var totalCompras = gestorCompras.ObtenerTotalCompras();
                var totalVentas = gestorVentas.ObtenerTotalVentas();
                var totalAjustes = gestorAjustes.ObtenerTotalAjustes();
                textBox5.Text = gestorVentas.ObtenerEfectivoReal(totalVentas, totalCompras, totalAjustes).ToString("C");

            }
            catch (InvalidOperationException ex)
            {
                MostrarError(ex.Message + " ¡ESTUPID@!");
            }
            catch (Exception ex)
            {
                // Errores inesperados (BD caídas, etc.)
                MostrarError("Error al procesar la venta:\n" + ex.Message);
            }
            finally
            {
                LimpiarCamposVenta();
            }
        }

        private void textBox3_KeyUp(object sender, KeyEventArgs e)
        {
        }

        private void textBox1_KeyUp(object sender, KeyEventArgs e)
        {
        }
        private void CancelarVenta(int idProducto, decimal cantidad)
        {
            var gestor = new GestorVentas();
            var solicitud = gestor.PrepararCancelacion(idProducto, cantidad);
            using var detalle = new ConfirmarCancelacion(solicitud);
            if (detalle.ShowDialog(this) != DialogResult.Yes) return;

            gestor.ConfirmarCancelacion(solicitud, detalle.Motivo);
            MessageBox.Show(this, $"Ventas canceladas: {solicitud.Ventas.Count}. " +
                $"Cantidad repuesta: {solicitud.CantidadTotal:0.00}.\nFolio: {solicitud.Folio}",
                "Cancelación confirmada", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        private void AgregarProducto(int idProducto, decimal cantidad)
        {
            var gi = new GestorInventario();
            gi.AgregarProductoInventario(idProducto, cantidad);
            MessageBox.Show("Entrada de inventario registrada correctamente.");
        }
        private void button3_Click(object sender, EventArgs e)
        {
            AgregarProductoNuevo frm = new AgregarProductoNuevo();
            frm.Show();
        }

        private void button4_Click(object sender, EventArgs e)
        {
            BuscarProducto frm = new BuscarProducto();
            frm.Show();
        }

        private void button6_Click(object sender, EventArgs e)
        {
            ActualizaPrecios frm = new ActualizaPrecios();
            frm.Show();
        }

        private void button5_Click(object sender, EventArgs e)
        {
            AgregarCompras frm = new AgregarCompras();
            frm.Show();
        }

        private void button7_Click(object sender, EventArgs e)
        {
            AgregarAjuste frm = new AgregarAjuste();
            frm.Show();
        }

        private void button8_Click(object sender, EventArgs e)
        {
            BuscarVentas frm = new BuscarVentas();
            frm.Show();
        }

        private void textBox3_TextChanged(object sender, EventArgs e)
        {
            InformarProducto();
        }
        private void InformarProducto()
        {
            // Una desconexión al confirmar no debe disparar más consultas durante la limpieza.
            if (limpiandoCampos) return;
            try
            {
                int idProducto = 1;
                decimal cantidadOPrecio = 1;
                if (textBox1.Text != "")
                {
                    idProducto = ValidarIdProducto();
                }
                if (textBox3.Text != "")
                {
                    cantidadOPrecio = ValidarCantidad2();
                }
                var gp = new GestorProductos();
                var producto = gp.ObtenerProductoID(idProducto);
                var gpr = new GestorPrecios();
                var precio = gpr.ObtenerPrecios(idProducto);

                var modo = ObtenerModoDeVenta();

                decimal precioVenta = gpr.CalcularPrecio(precio.PrecioVenta, cantidadOPrecio, modo);
                textBox2.Text = producto.Producto + " - " + precioVenta.ToString("C");
            }
            catch (InvalidOperationException ex)
            {
                textBox2.Text = ex.Message + " ¡ESTUPID@!";
            }
            catch (Exception ex)
            {
                // Errores inesperados (BD caídas, etc.)
                MostrarError("Error al procesar la venta:\n" + ex.Message);
                LimpiarCampos();
            }
        }
        private ModoVenta ObtenerModoDeVenta()
        {
            if (RBCantidad.Checked) return ModoVenta.Cantidad;
            if (RBPrecio.Checked) return ModoVenta.Precio;
            return ModoVenta.Otro;
        }

        private void RBCantidad_CheckedChanged(object sender, EventArgs e)
        {
            InformarProducto();
        }

        private void RBPrecio_CheckedChanged(object sender, EventArgs e)
        {
            InformarProducto();
        }

        private void RBAgregarProducto_CheckedChanged(object sender, EventArgs e)
        {
            InformarProducto();
        }

        private void RBCancelarVenta_CheckedChanged(object sender, EventArgs e)
        {
            InformarProducto();
        }
        private void bAgregarVentas_Click(object sender, EventArgs e)
        {
            try
            {
                OpenFileDialog ofd = new OpenFileDialog();
                ofd.Filter = "Archivos CSV (*.csv)|*.csv";
                if (ofd.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                var gestorLotes = new GestorLotes();
                gestorLotes.ProcesarArchivoEntrada(ofd);

            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo completar la importación: " + ex.Message);
            }
        }
        private void LimpiarCampos()
        {
            limpiandoCampos = true;
            try
            {
                LimpiarCamposVenta();
                textBox4.Clear();
                textBox5.Clear();
                textBox6.Clear();
            }
            finally
            {
                limpiandoCampos = false;
            }
        }
        private void LimpiarCamposVenta()
        {
            textBox1.Text = "";
            textBox2.Text = "";
            textBox3.Text = "";
            RBCantidad.Checked = true;
        }
        private void MostrarError(string msg)
        {
            MessageBox.Show(msg);
        }
        private int ValidarIdProducto()
        {
            if (textBox1.Text.IsNullOrEmpty())
            {
                throw new InvalidOperationException(
                    $"El ID={textBox1.Text} esta vacio");
            }
            if (!int.TryParse(textBox1.Text, out int intValidar))
            {
                throw new InvalidOperationException(
                    $"El ID={textBox1.Text} es incorrecto");
            }
            return intValidar;
        }
        private decimal ValidarCantidad()
        {
            if (textBox3.Text.IsNullOrEmpty())
            {
                throw new InvalidOperationException(
                    $"La Cantidad={textBox3.Text} esta vacia");
            }
            if (!decimal.TryParse(textBox3.Text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
                CultureInfo.CurrentCulture, out decimal decimalValidar))
            {
                throw new InvalidOperationException(
                    $"La Cantidad={textBox3.Text} es incorrecta");
            }
            if (decimalValidar <= 0)
            {
                throw new InvalidOperationException(
                    $"La Cantidad={textBox3.Text} debe ser mayor a ceros");
            }
            return decimalValidar;

        }
        private decimal ValidarCantidad2()
        {
            if (textBox3.Text.IsNullOrEmpty())
            {
                throw new InvalidOperationException(
                    $"La Cantidad={textBox3.Text} esta vacia");
            }
            if (!decimal.TryParse(textBox3.Text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
                CultureInfo.CurrentCulture, out decimal decimalValidar))
            {
                throw new InvalidOperationException(
                    $"La Cantidad={textBox3.Text} es incorrecta");
            }
            return decimalValidar;
        }
        private void ProcesarVenta(int idProducto, decimal cantidad)
        {
            var venta = new GestorVentas().ProcesarVenta(idProducto, cantidad, DateTime.Today);
            MessageBox.Show($"Venta registrada con éxito. Total: {venta.Precio:C}.");
        }
        private void ProcesarVentaPrecio(int idProducto, decimal precio)
        {
            var venta = new GestorVentas().ProcesarVentaPorPrecio(idProducto, precio, DateTime.Today);
            MessageBox.Show($"Venta registrada con éxito. Cantidad: {venta.Cantidad:0.00}. Total: {venta.Precio:C}.");
        }

        private void bRelacionCroquetaBulto_Click(object sender, EventArgs e)
        {
            RelCroquetasBulto frm = new RelCroquetasBulto();
            frm.Show();
        }
    }
}
