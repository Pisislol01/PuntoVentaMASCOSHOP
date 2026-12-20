using System;
using System.Globalization;
using System.Linq;

namespace MASCOSHOP.Business;

// Contrato común de las pantallas y el CSV. El separador no depende de Windows.
internal static class CapturaDecimal
{
    internal const decimal MaximoDecimal = 99999999.99m;
    private const NumberStyles Estilo = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint |
        NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;

    internal static decimal Leer(string texto, string campo)
    {
        // TryParse puede redondear una cadena demasiado precisa antes de que validemos la escala.
        if (string.IsNullOrWhiteSpace(texto) || texto.Contains('\0') || texto.Count(char.IsAsciiDigit) > 28 ||
            !decimal.TryParse(texto, Estilo, CultureInfo.InvariantCulture, out decimal valor))
            throw new InvalidOperationException(
                $"{campo} inválido. Use punto decimal, sin separadores de miles (ej. 1.25) y hasta 28 dígitos.");
        return valor;
    }

    internal static decimal Redondear(decimal valor) =>
        Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    // Para inventario, ventas, cancelación y cobro exacto. Nunca cambiar lo tecleado.
    internal static decimal Cantidad(decimal valor, string campo = "Cantidad")
    {
        if (valor <= 0 || valor > MaximoDecimal)
            throw new InvalidOperationException($"{campo} requiere una cifra positiva sin exceder 99999999.99.");
        if (valor != Redondear(valor))
            throw new InvalidOperationException($"{campo} admite como máximo dos decimales. Use punto decimal.");
        return valor;
    }

    // Solo los ajustes admiten cero explícito y valores negativos.
    internal static decimal Dinero(decimal valor, string campo, bool esAjuste = false)
    {
        if (Math.Abs(valor) > MaximoDecimal)
            throw new InvalidOperationException($"{campo} fuera de rango. El máximo absoluto es 99999999.99.");
        if (!esAjuste && valor <= 0)
            throw new InvalidOperationException($"{campo} debe ser mayor que cero.");
        decimal final = Redondear(valor);
        if (valor != 0 && final == 0)
            throw new InvalidOperationException($"{campo} quedaría en cero al redondear a centavos.");
        return final;
    }

    internal static string Texto(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);
    internal static string Moneda(decimal valor) => "$" + Texto(valor);
}
