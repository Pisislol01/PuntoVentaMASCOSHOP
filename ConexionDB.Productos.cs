using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace MASCOSHOP
{
    partial class ConexionDB
    {
        internal int InsertarProductoCompleto(string categoria, string subcategoria, string nombre,
            int cantidad, decimal compra, decimal venta)
        {
            int? idPendiente = null;
            try
            {
                return EnTransaccionInventario(tx =>
                {
                    // Reservar el extremo del índice hasta el commit, incluso con el catálogo vacío.
                    using var cmd = ComandoVenta(tx, """
                        DECLARE @id int, @ahora datetime = GETDATE();
                        SELECT @id = ISNULL(MAX(ID), 0) FROM dbo.Productos WITH (UPDLOCK, HOLDLOCK);
                        IF @id = 2147483647 THROW 51040, N'Se agotaron los ID de producto.', 1;
                        SET @id += 1;

                        INSERT dbo.Productos (ID, Categoria, Subcategoria, Producto, TimeStampAlta)
                        VALUES (@id, @Categoria, @Subcategoria, @Nombre, @ahora);
                        IF @@ROWCOUNT <> 1 THROW 51041, N'No se registró el producto.', 1;

                        INSERT dbo.Inventario (ID, Compra_ini, Compra, Venta, Existencia, TimeStampUltimaModificacion)
                        VALUES (@id, 0, @Cantidad, 0, @Cantidad, @ahora);
                        IF @@ROWCOUNT <> 1 THROW 51042, N'No se registró el inventario.', 1;

                        INSERT dbo.Precios (ID, Precio_compra, Precio_venta, TimeStampUltimaModificacion)
                        VALUES (@id, @Compra, @Venta, @ahora);
                        IF @@ROWCOUNT <> 1 THROW 51043, N'No se registraron los precios.', 1;

                        SELECT p.ID, p.Categoria, p.Subcategoria, p.Producto
                        FROM dbo.Productos p
                        JOIN dbo.Inventario i ON i.ID = p.ID
                        JOIN dbo.Precios r ON r.ID = p.ID
                        WHERE p.ID = @id AND i.Compra_ini = 0 AND i.Venta = 0
                          AND i.Compra = @Cantidad AND i.Existencia = @Cantidad
                          AND r.Precio_compra = @Compra AND r.Precio_venta = @Venta;
                        """);
                    cmd.Parameters.Add("@Categoria", SqlDbType.NVarChar, 255).Value = categoria;
                    cmd.Parameters.Add("@Subcategoria", SqlDbType.NVarChar, 255).Value = subcategoria;
                    cmd.Parameters.Add("@Nombre", SqlDbType.NVarChar, 255).Value = nombre;
                    cmd.Parameters.Add("@Cantidad", SqlDbType.Int).Value = cantidad;
                    ParametroDecimal(cmd, "@Compra", compra);
                    ParametroDecimal(cmd, "@Venta", venta);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read())
                            throw new InvalidOperationException("El alta quedó incompleta. Se revirtió la operación.");
                        // No aceptar pérdida de caracteres al convertir a varchar(255).
                        if (reader.GetString(1) != categoria || reader.GetString(2) != subcategoria ||
                            reader.GetString(3) != nombre)
                            throw new InvalidOperationException("El catálogo no puede guardar el texto sin alterarlo.");
                        int id = reader.GetInt32(0);
                        if (reader.Read() || reader.NextResult())
                            throw new InvalidOperationException("Respuesta inesperada al dar de alta el producto.");
                        idPendiente = id;
                        return id;
                    }
                });
            }
            catch (Exception ex) when (idPendiente.HasValue)
            {
                throw new AltaInciertaException(idPendiente.Value, ex);
            }
        }
    }

    internal sealed class AltaInciertaException(int id, Exception causa) : Exception(
        $"No se pudo verificar la confirmación del alta. Revise el ID {id}, el nombre, inventario y precios antes de repetirla.", causa);
}
