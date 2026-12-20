using System.Globalization;

namespace MASCOSHOP;

// Solo para presentar resultados. La captura y el CSV siguen sin separadores de miles.
internal static class FormatoNumerico
{
    internal const string FormatoMoneda = "C2";
    internal const string FormatoCantidad = "N2";

    // El formato base invariable usa coma de miles y punto decimal en cualquier equipo.
    internal static readonly NumberFormatInfo Proveedor = NumberFormatInfo.ReadOnly(new NumberFormatInfo
    {
        CurrencySymbol = "$",
        CurrencyNegativePattern = 1 // -$1,234.50
    });

    internal static string Moneda(decimal valor) => valor.ToString(FormatoMoneda, Proveedor);
    internal static string Numero(decimal valor) => valor.ToString(FormatoCantidad, Proveedor);
    internal static string Entero(int valor) => valor.ToString("N0", Proveedor);

    // La confirmación debe distinguir el valor original del importe final en centavos.
    internal static string MonedaOriginal(decimal valor) => valor.ToString($"C{valor.Scale}", Proveedor);
}
