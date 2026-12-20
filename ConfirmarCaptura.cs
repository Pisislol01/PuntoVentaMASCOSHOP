using System.Globalization;
using System.Windows.Forms;
using MASCOSHOP.Business;

namespace MASCOSHOP;

internal static class ConfirmarCaptura
{
    internal static (decimal Valor, string Detalle) Importe(string texto, string campo, bool esAjuste = false)
    {
        decimal original = CapturaDecimal.Leer(texto, campo);
        decimal valor = CapturaDecimal.Dinero(original, campo, esAjuste);
        string detalle = $"{campo}  {CapturaDecimal.Moneda(valor)}";
        if (original != valor)
            detalle += $"  (redondeado desde {original.ToString(CultureInfo.InvariantCulture)})";
        return (valor, detalle);
    }

    internal static bool Guardar(IWin32Window ventana, string titulo, string detalle) =>
        MessageBox.Show(ventana, detalle + "\n\n¿Guardar estos valores?", titulo,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
}
