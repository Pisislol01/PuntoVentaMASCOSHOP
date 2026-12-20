using MASCOSHOP.Business;
using MASCOSHOP.DTO;
using System;
using System.Windows.Forms;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace MASCOSHOP
{
    public partial class AgregarCompras : Form
    {
        public AgregarCompras()
        {
            InitializeComponent();
            dataGridView1.DefaultCellStyle.FormatProvider = System.Globalization.CultureInfo.InvariantCulture;
        }

        private void textBox2_TextChanged(object sender, EventArgs e)
        {
        }

        private void button1_Click(object sender, EventArgs e)
        {
            try
            {
                var descripcion = ValidarString(textBox1.Text);
                var importe = ConfirmarCaptura.Importe(textBox2.Text, "Importe de compra");
                if (!ConfirmarCaptura.Guardar(this, "Registrar compra",
                    $"{descripcion}\n{importe.Detalle}")) return;

                new GestorCompras().AgregarNuevaCompra(descripcion, importe.Valor);
                LimpiarCampos();
                MessageBox.Show("Compra registrada.");
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error inesperado: " + ex.Message);
            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            try
            {
                dataGridView1.Columns.Clear();
                dataGridView1.Rows.Clear();

                dataGridView1.ColumnCount = 4;
                dataGridView1.Columns[0].HeaderText = "ID";
                dataGridView1.Columns[1].HeaderText = "Descripción";
                dataGridView1.Columns[2].HeaderText = "Precio";
                dataGridView1.Columns[3].HeaderText = "Fecha";

                var gestorCompras = new GestorCompras();
                var compras = gestorCompras.ObtenerCompras();

                foreach (var compra in compras)
                {
                    dataGridView1.Rows.Add(
                        compra.ID,
                        compra.Descripcion,
                        compra.Precio,
                        compra.Fecha.ToString("yyyy-MM-dd") // <- opcional
                    );
                }
                dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            }
            catch(Exception ex)
            {
                MessageBox.Show("Error inesperado: " + ex.Message);
            }
            finally
            {
                LimpiarCampos();
            }
        }
        private string ValidarString(string cadena)
        {
            if (string.IsNullOrEmpty(cadena))
            {
                throw new InvalidOperationException(
                    $"La Descripción está vacía.");
            }
            if (cadena.Length > 100)
            {
                throw new InvalidOperationException(
                    $"La Descripción '{cadena}' no puede tener más de 50 caracteres.");
            }
            return cadena;
        }
        private void LimpiarCampos()
        {
            textBox1.Text = "";
            textBox2.Text = "";
        }
    }
}
