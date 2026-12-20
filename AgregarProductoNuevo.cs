using MASCOSHOP.Business;
using System;
using System.Windows.Forms;

namespace MASCOSHOP
{
    public partial class AgregarProductoNuevo : Form
    {
        public AgregarProductoNuevo()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            try
            {
                button1.Enabled = false;
                if (!int.TryParse(textBox4.Text, out int cantidad))
                    throw new InvalidOperationException("Escriba una cantidad inicial entera.");
                var compra = ConfirmarCaptura.Importe(textBox5.Text, "Precio de compra");
                var venta = ConfirmarCaptura.Importe(textBox6.Text, "Precio de venta");
                if (!ConfirmarCaptura.Guardar(this, "Alta de producto",
                    $"{textBox3.Text} · Cantidad inicial {FormatoNumerico.Entero(cantidad)}\n{compra.Detalle}\n{venta.Detalle}")) return;

                int id = new GestorProductos().DarDeAlta(comboBox1.Text, comboBox2.Text,
                    textBox3.Text, cantidad, compra.Valor, venta.Valor);
                LimpiarCampos();
                MessageBox.Show(this, $"Producto agregado con ID {id}.", "Alta de producto");
            }
            catch (AltaInciertaException ex)
            {
                MessageBox.Show(this, ex.Message, "Verificar alta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Alta no realizada", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed) button1.Enabled = true;
            }
        }

        private void textBox4_TextChanged(object sender, EventArgs e)
        {
        }

        private void textBox5_TextChanged(object sender, EventArgs e)
        {
        }

        private void textBox6_TextChanged(object sender, EventArgs e)
        {
        }

        private void AgregarProductoNuevo_Load(object sender, EventArgs e)
        {
            try
            {
                var gestorProductos = new Business.GestorProductos();
                var categorias = gestorProductos.ObtenerCategorias();
                comboBox1.Items.Clear();
                comboBox1.Items.AddRange(categorias.ToArray());
                var subCategorias = gestorProductos.BuscarSubCategoria();
                comboBox2.Items.Clear();
                comboBox2.Items.AddRange(subCategorias.ToArray());
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Error al cargar las categorías", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void LimpiarCampos()
        {
            comboBox1.Text = "";
            comboBox2.Text = "";
            textBox3.Text = "";
            textBox4.Text = "";
            textBox5.Text = "";
            textBox6.Text = "";
        }
    }
}
