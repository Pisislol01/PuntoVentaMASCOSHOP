using System;
using System.Collections.Generic;
using System.Linq;

namespace MASCOSHOP.DTO
{
    // ID identifica al producto. VentaId identifica una sola fila, incluso en ventas idénticas.
    internal sealed record VentaParaCancelar(long VentaId, int ID, decimal Cantidad,
        decimal Precio, decimal Ganancia, DateTime Fecha, DateTime Alta, DateTime Modificacion);

    internal sealed class CancelacionVenta
    {
        public Guid Folio { get; } = Guid.NewGuid();
        public IReadOnlyList<VentaParaCancelar> Ventas { get; }
        public int IdProducto => Ventas[0].ID;
        public decimal CantidadUnitaria => Ventas[0].Cantidad;
        public DateTime Fecha => Ventas[0].Fecha;
        public decimal CantidadTotal => Ventas.Sum(v => v.Cantidad);
        public decimal Importe => Ventas.Sum(v => v.Precio);
        public decimal Ganancia => Ventas.Sum(v => v.Ganancia);

        internal CancelacionVenta(IEnumerable<VentaParaCancelar> filas)
        {
            Ventas = Array.AsReadOnly(filas.ToArray());
            if (Ventas.Count == 0)
                throw new InvalidOperationException("No hay ventas de hoy con ese producto y cantidad.");
        }

        // Tanto la vista previa como la relectura y la consulta del folio se ordenan por VentaId.
        internal void ValidarCoincidencias(IReadOnlyList<VentaParaCancelar> actuales)
        {
            if (!Ventas.SequenceEqual(actuales))
                throw new InvalidOperationException(
                    "Las ventas cambiaron. Vuelva a consultar y revise el detalle antes de cancelar.");
        }
    }

    internal sealed class CancelacionInciertaException : Exception
    {
        internal CancelacionInciertaException(Guid folio, Exception causa)
            : base($"No se pudo verificar la confirmación de la cancelación.\nFolio: {folio}\n" +
                   "No repita la operación. Consulte el folio en ReversionesVenta antes de continuar.", causa) { }
    }
}
