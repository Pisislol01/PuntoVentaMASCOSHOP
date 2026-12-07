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
        public void ActualizarInventarioCancelarVenta(int idProducto, decimal cantidadTotal)
        {
            var inventario = conexion.SelectInventarioID2(idProducto);
            inventario.Venta -= cantidadTotal;
            inventario.Existencia += cantidadTotal;
            conexion.UpddateInventarioID2(inventario);
        }
        public void AgregarInventarioNuevo(int idProducto, int numeroProductosComprados)
        {
            conexion.InsertInventario(idProducto, numeroProductosComprados);
        }
    }
}
