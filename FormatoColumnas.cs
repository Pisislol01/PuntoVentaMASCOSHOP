using System.Windows.Forms;

namespace MASCOSHOP;

internal static class FormatoColumnas
{
    internal static void ComoImporte(this DataGridViewColumn columna) =>
        Configurar(columna, FormatoNumerico.FormatoMoneda);

    internal static void ComoCantidad(this DataGridViewColumn columna) =>
        Configurar(columna, FormatoNumerico.FormatoCantidad);

    private static void Configurar(DataGridViewColumn columna, string formato)
    {
        // Conservar el decimal original para los totales y la ordenación numérica.
        columna.ValueType = typeof(decimal);
        columna.DefaultCellStyle.FormatProvider = FormatoNumerico.Proveedor;
        columna.DefaultCellStyle.Format = formato;
        columna.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
    }
}
