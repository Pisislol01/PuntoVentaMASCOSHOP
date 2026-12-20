using MASCOSHOP.Business;
using MASCOSHOP.DTO;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace MASCOSHOP
{
    public partial class ActualizaPrecios : Form
    {
        public ActualizaPrecios()
        {
            InitializeComponent();
        }

        private void textBox1_TextChanged(object sender, EventArgs e)
        {

            try
            {
                var idProducto = ValidarInt(textBox1);
                var gestorProductos = new GestorProductos();
                var productos = gestorProductos.ObtenerProductoID(idProducto);
                textBox2.Text = productos.Producto;
                var gestorPrecios = new GestorPrecios();
                var precios = gestorPrecios.ObtenerPrecios(idProducto);
                MostrarPrecios(precios);
            }
            catch (InvalidOperationException ex)
            {
                textBox2.Text =  "Error: " + ex.Message;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
            finally
            {
                if(textBox1.Text.Length == 0)
                {
                    LimpiarCampos();
                }
            }
        }

        internal void MostrarPrecios(Precios precios)
        {
            textBox3.Text = FormatoNumerico.Moneda(precios.PrecioCompra);
            textBox4.Text = FormatoNumerico.Moneda(precios.PrecioVenta);
        }

        private void textBox6_TextChanged(object sender, EventArgs e)
        {
        }

        private void textBox5_TextChanged(object sender, EventArgs e)
        {
        }

        private void button1_Click(object sender, EventArgs e)
        {
            try
            {
                int id = ValidarInt(textBox1);
                var compra = ConfirmarCaptura.Importe(textBox5.Text, "Precio de compra");
                var venta = ConfirmarCaptura.Importe(textBox6.Text, "Precio de venta");
                if (!ConfirmarCaptura.Guardar(this, "Actualizar precios",
                    $"Producto {id} · {textBox2.Text}\n{compra.Detalle}\n{venta.Detalle}")) return;

                new GestorPrecios().ActualizarPreciosID(new Precios
                {
                    ID = id, PrecioCompra = compra.Valor, PrecioVenta = venta.Valor
                });
                LimpiarCampos();
                MessageBox.Show("Precios actualizados.");
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }
        private void LimpiarCampos()
        {
            textBox1.Text = "";
            textBox2.Text = "";
            textBox3.Text = "";
            textBox4.Text = "";
            textBox5.Text = "";
            textBox6.Text = "";
        }
        private int ValidarInt(TextBox tb)
        {
            if (tb.Text.IsNullOrEmpty())
            {
                throw new InvalidOperationException(
                    $"El ID={tb.Text} esta vacio");
            }
            if (!int.TryParse(textBox1.Text, out int intValidar))
            {
                throw new InvalidOperationException(
                    $"El ID={tb.Text} es incorrecto");
            }
            return intValidar;
        }
    }
}
