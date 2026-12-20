using System;
using System.IO;
using static MASCOSHOP.FormatoNumerico;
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
        private decimal? precioMostrado;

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
            catch (InventarioInsuficienteException ex)
            {
                MostrarError($"Inventario insuficiente para el producto {ex.IdProducto}.\n" +
                    $"Disponible {Numero(ex.Disponible)} · Solicitado {Numero(ex.Solicitado)}");
            }
            catch (InvalidOperationException ex)
            {
                MostrarError(ex.Message);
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
                var gestorAjustes = new GestorAjustes();
                var ajustes = gestorAjustes.ObtenerAjustesPorFecha(DateTime.Today);
                decimal ganancia = gestorVentas.ObtenerGananciaTotal(ventas, ajustes);
                var gestorCompras = new GestorCompras();
                var totalCompras = gestorCompras.ObtenerTotalCompras();
                var totalVentas = gestorVentas.ObtenerTotalVentas();
                var totalAjustes = gestorAjustes.ObtenerTotalAjustes();
                decimal efectivo = gestorVentas.ObtenerEfectivoReal(totalVentas, totalCompras, totalAjustes);
                MostrarCorte(ventas.Precio, efectivo, ganancia);
            }
            catch (InvalidOperationException ex)
            {
                MostrarError(ex.Message);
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

        internal void MostrarCorte(decimal ventas, decimal efectivo, decimal ganancia)
        {
            textBox4.Text = Moneda(ventas);
            textBox5.Text = Moneda(efectivo);
            textBox6.Text = Moneda(ganancia);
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
            MessageBox.Show(this, $"Ventas canceladas: {Entero(solicitud.Ventas.Count)}. " +
                $"Cantidad repuesta: {Numero(solicitud.CantidadTotal)}.\nFolio: {solicitud.Folio}",
                "Cancelación confirmada", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        private void AgregarProducto(int idProducto, decimal cantidad)
        {
            var gi = new GestorInventario();
            gi.AgregarProductoInventario(idProducto, cantidad);
            MessageBox.Show($"Entrada registrada. Cantidad {Numero(cantidad)}.");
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
            precioMostrado = null;
            if (limpiandoCampos) return;
            if (textBox1.Text.Length == 0)
            {
                textBox2.Clear();
                return;
            }
            try
            {
                int idProducto = ValidarIdProducto();
                bool capturado = textBox3.Text.Length > 0;
                decimal valor = capturado ? ValidarCantidad() : 1m;
                var producto = new GestorProductos().ObtenerProductoID(idProducto);
                var gestor = new GestorPrecios();
                decimal unitario = gestor.ObtenerPrecios(idProducto).PrecioVenta;
                var modo = ObtenerModoDeVenta();
                decimal total = capturado ? gestor.CalcularPrecio(unitario, valor, modo) : unitario;
                string detalle = Moneda(total);
                if (capturado)
                {
                    decimal cantidad = modo == ModoVenta.Precio
                        ? GestorVentas.CantidadPorImporte(valor, unitario) : valor;
                    detalle = modo == ModoVenta.Otro
                        ? $"Cantidad {Numero(cantidad)} · Precio unitario {Moneda(unitario)}"
                        : $"Total {Moneda(total)} · Cantidad {Numero(cantidad)}";
                    precioMostrado = unitario;
                }
                textBox2.Text = $"{detalle} · {producto.Producto}";
            }
            catch (InvalidOperationException ex)
            {
                textBox2.Text = ex.Message;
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
            string campo = RBPrecio.Checked ? "Importe" : "Cantidad";
            return CapturaDecimal.Cantidad(CapturaDecimal.Leer(textBox3.Text, campo), campo);
        }
        private decimal PrecioEnPantalla() => precioMostrado ??
            throw new InvalidOperationException("Revise la cantidad y el precio antes de confirmar.");

        private void ProcesarVenta(int idProducto, decimal cantidad)
        {
            var venta = new GestorVentas().ProcesarVenta(idProducto, cantidad, DateTime.Today,
                precioMostrado: PrecioEnPantalla());
            MessageBox.Show($"Venta registrada con éxito. Total: {Moneda(venta.Precio)}.");
        }
        private void ProcesarVentaPrecio(int idProducto, decimal precio)
        {
            var venta = new GestorVentas().ProcesarVentaPorPrecio(idProducto, precio, DateTime.Today, PrecioEnPantalla());
            MessageBox.Show($"Venta registrada con éxito. Cantidad: {Numero(venta.Cantidad)}. Total: {Moneda(venta.Precio)}.");
        }

        private void bRelacionCroquetaBulto_Click(object sender, EventArgs e)
        {
            RelCroquetasBulto frm = new RelCroquetasBulto();
            frm.Show();
        }
    }
}
