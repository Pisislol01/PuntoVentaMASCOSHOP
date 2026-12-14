using System.Drawing;
using System.Windows.Forms;
using MASCOSHOP.DTO;

namespace MASCOSHOP
{
    internal sealed class ConfirmarCancelacion : Form
    {
        internal ConfirmarCancelacion(CancelacionVenta solicitud)
        {
            Text = "Confirmar cancelación de ventas";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(650, 385);
            MinimumSize = new Size(560, 350);
            Padding = new Padding(12);

            var resumen = new Label
            {
                Dock = DockStyle.Top, Height = 88,
                Text = $"¿Cancelar todas las ventas de la lista? Operaciones: {solicitud.Ventas.Count}\n" +
                       $"Producto {solicitud.IdProducto}   ·   {solicitud.Fecha:dd/MM/yyyy}   ·   " +
                       $"Cantidad por venta {solicitud.CantidadUnitaria:0.00}\n" +
                       $"Reposición {solicitud.CantidadTotal:0.00}   ·   Importe {solicitud.Importe:C}   ·   " +
                       $"Ganancia {solicitud.Ganancia:C}\nFolio {solicitud.Folio}"
            };
            var lista = new ListView { Dock = DockStyle.Fill, View = View.Details,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, FullRowSelect = true, TabStop = false };
            lista.Columns.Add("Venta", 130);
            lista.Columns.Add("Hora de alta", 110);
            lista.Columns.Add("Cantidad", 110, HorizontalAlignment.Right);
            lista.Columns.Add("Importe", 120, HorizontalAlignment.Right);
            lista.Columns.Add("Ganancia", 120, HorizontalAlignment.Right);
            foreach (var v in solicitud.Ventas)
            {
                lista.Items.Add(new ListViewItem(new[] { v.VentaId.ToString(), v.Alta.ToString("HH:mm:ss"),
                    v.Cantidad.ToString("0.00"), v.Precio.ToString("C"), v.Ganancia.ToString("C") }));
            }

            var volver = new Button { Text = "Volver sin cancelar", DialogResult = DialogResult.No, AutoSize = true };
            var confirmar = new Button { Text = "Sí, cancelar todas", DialogResult = DialogResult.Yes, AutoSize = true };
            var botones = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42,
                FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
            botones.Controls.Add(volver);
            botones.Controls.Add(confirmar);
            Controls.Add(lista);
            Controls.Add(resumen);
            Controls.Add(botones);
            AcceptButton = CancelButton = volver;
            ActiveControl = volver;
        }
    }
}
