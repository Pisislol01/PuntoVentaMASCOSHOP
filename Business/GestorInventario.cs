using MASCOSHOP.DTO;
using System;

namespace MASCOSHOP.Business
{
    // El log CSV conserva el mensaje original. La caja puede presentar las cifras por separado.
    internal sealed class InventarioInsuficienteException(int id, decimal disponible, decimal solicitado)
        : InvalidOperationException($"Inventario insuficiente (ID={id}, disponible={disponible}, solicitado={solicitado}).")
    {
        internal int IdProducto { get; } = id;
        internal decimal Disponible { get; } = disponible;
        internal decimal Solicitado { get; } = solicitado;
    }

    internal class GestorInventario
    {
        private readonly ConexionDB conexion;
        public GestorInventario() : this(new ConexionDB()) { }

        internal GestorInventario(ConexionDB conexion)
        {
            this.conexion = conexion;
        }

        public Inventario AsegurarInventarioDisponible(ConexionDB db,
            Microsoft.Data.SqlClient.SqlTransaction tx, int idProducto, decimal cantidad)
        {
            var inventario = db.LeerInventarioVenta(tx, idProducto);
            if (inventario.Existencia < 0)
                throw new InvalidOperationException("El inventario tiene existencia negativa; revise el producto.");
            if (inventario.Existencia < cantidad)
            {
                var gestor = new GestorRelacionCroquetaBulto();
                gestor.ConvertirBultoACroquetas(db, tx, inventario, cantidad);
            }
            if (inventario.Existencia < cantidad)
                throw new InventarioInsuficienteException(idProducto, inventario.Existencia, cantidad);
            return inventario;
        }
        public void ActualizarInventarioVenta(ConexionDB db,
            Microsoft.Data.SqlClient.SqlTransaction tx, Inventario inventario, decimal cantidad)
        {
            inventario.Venta += cantidad;
            inventario.Existencia -= cantidad;
            db.GuardarInventarioVenta(tx, inventario);
        }
        public void AgregarProductoInventario(int idProducto, decimal cantidad)
        {
            if (idProducto <= 0)
                throw new InvalidOperationException("El ID debe ser mayor a cero.");
            CapturaDecimal.Cantidad(cantidad);

            conexion.EnTransaccionInventario(tx => conexion.SumarEntradaInventario(tx, idProducto, cantidad));
        }

        internal static void ReponerCancelacion(Inventario inventario, decimal cantidad)
        {
            if (cantidad <= 0 || inventario.Venta < cantidad)
                throw new InvalidOperationException("La venta acumulada en inventario no cubre la cancelación. Revise el saldo.");
            if (inventario.Existencia + cantidad > CapturaDecimal.MaximoDecimal)
                throw new InvalidOperationException("La reposición excede la capacidad del inventario.");

            inventario.Venta -= cantidad;
            inventario.Existencia += cantidad;
        }
    }
}
