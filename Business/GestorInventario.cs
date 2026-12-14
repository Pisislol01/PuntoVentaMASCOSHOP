using MASCOSHOP.DTO;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace MASCOSHOP.Business
{
    internal class GestorInventario
    {
        private readonly ConexionDB conexion;
        public GestorInventario()
        {
            conexion = new ConexionDB();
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
                throw new InvalidOperationException($"Inventario insuficiente (ID={idProducto}, disponible={inventario.Existencia}, solicitado={cantidad}).");
            return inventario;
        }
        public void ActualizarInventarioVenta(ConexionDB db,
            Microsoft.Data.SqlClient.SqlTransaction tx, Inventario inventario, decimal cantidad)
        {
            inventario.Venta += cantidad;
            inventario.Existencia -= cantidad;
            db.GuardarInventarioVenta(tx, inventario);
        }
        public void AgregarProductoInventario(int idproducto, decimal cantidad)
        {
            var inventario = conexion.SelectInventarioID2(idproducto);
            inventario.Compra += cantidad;
            inventario.Existencia += cantidad;
            conexion.UpddateInventarioID2(inventario);

        }
        internal static void ReponerCancelacion(Inventario inventario, decimal cantidad)
        {
            if (cantidad <= 0 || inventario.Venta < cantidad)
                throw new InvalidOperationException("La venta acumulada en inventario no cubre la cancelación. Revise el saldo.");
            if (inventario.Existencia + cantidad > GestorVentas.MaximoDecimal)
                throw new InvalidOperationException("La reposición excede la capacidad del inventario.");

            inventario.Venta -= cantidad;
            inventario.Existencia += cantidad;
        }

        public void AgregarInventarioNuevo(int idProducto, int numeroProductosComprados)
        {
            conexion.InsertInventario(idProducto, numeroProductosComprados);
        }
    }
}
