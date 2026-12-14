using MASCOSHOP.DTO;
using System;
using System.Collections.Generic;

namespace MASCOSHOP.Business
{
    internal class GestorProductos
    {
        private readonly ConexionDB conexion;
        public GestorProductos() : this(new ConexionDB()) { }

        internal GestorProductos(ConexionDB conexion)
        {
            this.conexion = conexion;
        }

        public void VerificarExistenciaProducto(int idProducto)
        {
            conexion.SelectProductoId(idProducto);
        }
        public Productos ObtenerProductoID(int idProducto)
        {
            return conexion.SelectProductoId2(idProducto);            
        }
        public List<ProductoDTO> RegresarProductoBuscarPorNombre (string buscarNombre)
        {
            return conexion.BuscarProductoNombre(buscarNombre);
        }
        public List<string> ObtenerCategorias()
        {
            return conexion.BuscarCategorias();
        }
        public List<string> BuscarSubCategoria()
        {
            return conexion.BuscarSubCategoria();
        }

        public int DarDeAlta(string categoria, string subcategoria, string nombre,
            int cantidad, decimal compra, decimal venta)
        {
            ValidarTexto(categoria, "Categoría");
            ValidarTexto(subcategoria, "Subcategoría");
            ValidarTexto(nombre, "Producto");
            if (cantidad <= 0 || cantidad > GestorVentas.MaximoDecimal)
                throw new InvalidOperationException("La cantidad inicial debe estar entre 1 y 99,999,999.");

            return conexion.InsertarProductoCompleto(categoria, subcategoria, nombre, cantidad,
                ValidarPrecio(compra, "compra"), ValidarPrecio(venta, "venta"));
        }

        private static void ValidarTexto(string valor, string campo)
        {
            if (string.IsNullOrWhiteSpace(valor) || valor.Length > 255)
                throw new InvalidOperationException($"{campo} requiere entre 1 y 255 caracteres.");
        }

        private static decimal ValidarPrecio(decimal valor, string tipo)
        {
            // Conservar el redondeo de DECIMAL(10,2) sin permitir que un precio positivo quede en cero.
            var precio = GestorVentas.Redondear(valor);
            if (precio <= 0 || valor > GestorVentas.MaximoDecimal)
                throw new InvalidOperationException($"El precio de {tipo} debe ser positivo al redondear a centavos y no exceder 99,999,999.99.");
            return precio;
        }
    }
}
