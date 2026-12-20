using System.Drawing;
using System.Windows.Forms;
using MASCOSHOP.Business;
using MASCOSHOP.DTO;
using static MASCOSHOP.FormatoNumerico;

namespace MASCOSHOP
{
    internal sealed class ConfirmarCancelacion : Form
    {
        private readonly TextBox motivo = new TextBox { Dock = DockStyle.Top, MaxLength = 250 };
        internal string Motivo => motivo.Text;

        internal ConfirmarCancelacion(CancelacionVenta solicitud)
        {
            Text = "Confirmar cancelación de ventas";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(700, 465);
            MinimumSize = new Size(660, 410);
            Padding = new Padding(12);

            var resumen = new Label
            {
                Dock = DockStyle.Top, Height = 88,
                Text = $"Se cancelará el grupo completo. Ventas incluidas: {Entero(solicitud.Ventas.Count)}\n" +
                       $"Producto {solicitud.IdProducto}   ·   {solicitud.Fecha:dd/MM/yyyy}   ·   " +
                       $"Cantidad por venta {Numero(solicitud.CantidadUnitaria)}\n" +
                       $"Reposición {Numero(solicitud.CantidadTotal)}   ·   Importe {Moneda(solicitud.Importe)}   ·   " +
                       $"Ganancia {Moneda(solicitud.Ganancia)}\nFolio {solicitud.Folio}"
            };
            var lista = new ListView { Dock = DockStyle.Fill, View = View.Details,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, TabStop = false };
            // Permitir desplazarse sin sugerir que se pueden cancelar filas individuales.
            lista.ItemSelectionChanged += (_, e) => { if (e.IsSelected) e.Item.Selected = false; };
            lista.Columns.Add("Venta", 130);
            lista.Columns.Add("Hora de alta", 110);
            lista.Columns.Add("Cantidad", 110, HorizontalAlignment.Right);
            lista.Columns.Add("Importe", 120, HorizontalAlignment.Right);
            lista.Columns.Add("Ganancia", 120, HorizontalAlignment.Right);
            foreach (var v in solicitud.Ventas)
            {
                lista.Items.Add(new ListViewItem(new[] { v.VentaId.ToString(), v.Alta.ToString("HH:mm:ss"),
                    Numero(v.Cantidad), Moneda(v.Precio), Moneda(v.Ganancia) }));
            }

            var captura = new Panel { Dock = DockStyle.Bottom, Height = 62, Padding = new Padding(0, 6, 0, 0) };
            captura.Controls.Add(motivo);
            captura.Controls.Add(new Label { Dock = DockStyle.Top, Height = 23,
                Text = "Motivo de cancelación (obligatorio, máximo 250 caracteres)" });

            var volver = new Button { Text = "Volver sin cancelar", DialogResult = DialogResult.No, AutoSize = true };
            var confirmar = new Button { Text = "Sí, cancelar todas", DialogResult = DialogResult.Yes, AutoSize = true };
            confirmar.Enabled = false;
            motivo.TextChanged += (_, _) => confirmar.Enabled = GestorVentas.MotivoValido(Motivo);
            var botones = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42,
                FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
            botones.Controls.Add(volver);
            botones.Controls.Add(confirmar);
            Controls.Add(lista);
            Controls.Add(resumen);
            Controls.Add(captura);
            Controls.Add(botones);
            AcceptButton = CancelButton = volver;
            ActiveControl = volver;
        }
    }
}
