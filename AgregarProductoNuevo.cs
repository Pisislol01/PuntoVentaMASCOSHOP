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
                if (!decimal.TryParse(textBox5.Text, out decimal compra))
                    throw new InvalidOperationException("Revise el precio de compra.");
                if (!decimal.TryParse(textBox6.Text, out decimal venta))
                    throw new InvalidOperationException("Revise el precio de venta.");

                int id = new GestorProductos().DarDeAlta(comboBox1.Text, comboBox2.Text,
                    textBox3.Text, cantidad, compra, venta);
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
