using System;
using System.IO;
using System.Linq;
using Microsoft.Data.SqlClient;
using MASCOSHOP.Business;
using static MASCOSHOP.Pruebas.H01.Program;

namespace MASCOSHOP.Pruebas.H01;

internal static partial class Integracion
{
    // Solo en la instancia desechable creada por ProbarLocalDB.ps1. Nunca en --sql.
    private static void ProbarAltas(SqlConnection db, string cadena)
    {
        void Ejecutar(string sql)
        {
            using var cmd = new SqlCommand(sql, db);
            cmd.ExecuteNonQuery();
        }
        bool Cantidades(int filas)
        {
            using var cmd = new SqlCommand("""
                SELECT (SELECT COUNT(*) FROM dbo.Productos), (SELECT COUNT(*) FROM dbo.Inventario),
                       (SELECT COUNT(*) FROM dbo.Precios);
                """, db);
            using var r = cmd.ExecuteReader();
            return r.Read() && Enumerable.Range(0, 3).All(i => r.GetInt32(i) == filas);
        }

        Comprobar(Cantidades(0), "T10 catálogo nuevo sin datos");
        int Alta(string nombre, ConexionDB conexion = null) =>
            new GestorProductos(conexion ?? new ConexionDB(cadena))
                .DarDeAlta("H04", "Pruebas", nombre, 7, 12.50m, 19.995m);

        void ForzarFallo(string tabla, string columna)
        {
            Ejecutar($"ALTER TABLE dbo.{tabla} ADD CONSTRAINT CK_PruebaH04 CHECK ({columna} < 0);");
            bool fallo = false;
            try { Alta("Forzar fallo de " + tabla); }
            catch (SqlException ex) when (ex.Number == 547 && ex.Message.Contains("CK_PruebaH04"))
            {
                fallo = true;
            }
            finally { Ejecutar($"ALTER TABLE dbo.{tabla} DROP CONSTRAINT CK_PruebaH04;"); }
            Comprobar(fallo && Cantidades(0), "T11 sin altas parciales al fallar " + tabla);
        }
        ForzarFallo("Inventario", "Compra");
        ForzarFallo("Precios", "Precio_venta");

        int primero = Alta("Croqueta d'Ángel kg");
        var productos = new GestorProductos(new ConexionDB(cadena));
        Comprobar(primero == 1 && Cantidades(1) &&
            productos.RegresarProductoBuscarPorNombre(" d'Ángel ").Single() is
                { ID: 1, Existencia: 7, PrecioVenta: 20 },
            "T10/T11/T23 primer producto visible con espacios, acento y apóstrofe");

        int a = 0, b = 0;
        DosCajas(() => a = Alta("Pieza A"), () => b = Alta("Pieza B"));
        Comprobar(a != b && Cantidades(3) &&
            productos.RegresarProductoBuscarPorNombre("Pieza A").Single().ID == a &&
            productos.RegresarProductoBuscarPorNombre("Pieza B").Single().ID == b &&
            productos.RegresarProductoBuscarPorNombre("Croqueta").Single().ID == primero,
            "T10 dos altas simultáneas entregan sus propios ID y preservan el anterior");

        var sinAcuse = new ConexionSinAcuse(cadena, aplicar: true);
        bool aviso = false;
        try { Alta("Prueba sin acuse", sinAcuse); }
        catch (AltaInciertaException ex) { aviso = ex.Message.Contains("ID 4"); }
        Comprobar(aviso && sinAcuse.Intentos == 1 && Cantidades(4),
            "T11 alta incierta avisa con ID y no reintenta");

        var ventas = new GestorVentas(new ConexionDB(cadena));
        var hoy = DateTime.Today;
        Comprobar(ventas.ObtenerVentasPorFecha(hoy) is { Precio: 0, Ganancia: 0 } &&
            ventas.ObtenerVentasPorFecha2(hoy).Count == 0, "T23 día sin ventas");
        ventas.ProcesarVenta(primero, 1.5m, hoy);
        ventas.ProcesarVenta(a, 1, hoy);
        var detalle = ventas.ObtenerVentasPorFecha2(hoy);
        var corte = ventas.ObtenerVentasPorFecha(hoy);
        Comprobar(detalle.Count == 2 && corte.Precio == 50 && corte.Ganancia == 18.75m &&
            corte.Precio == detalle.Sum(v => v.Precio) && corte.Ganancia == detalle.Sum(v => v.Ganancia),
            "T11/T23 caja vende ambos productos y concilia importes de kilos y piezas");

        Ejecutar("""
            INSERT dbo.Productos (ID, Categoria, Subcategoria, Producto)
            VALUES (5, 'H04', 'Pruebas', 'Sin precio'), (6, 'H04', 'Pruebas', 'Sin inventario'),
                   (7, 'H04', 'Pruebas', 'Sin ambos');
            INSERT dbo.Inventario (ID, Compra_ini, Compra, Venta, Existencia, TimeStampUltimaModificacion)
            VALUES (5, 0, 1, 0, 1, GETDATE());
            INSERT dbo.Precios (ID, Precio_compra, Precio_venta, TimeStampUltimaModificacion)
            VALUES (6, 1, 2, GETDATE());
            """);
        string diagnostico = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ConciliarAltasProductos.sql"));
        using var consulta = new SqlCommand(diagnostico, db);
        using var lector = consulta.ExecuteReader();
        bool Faltan(int id, bool inventario, bool precios) =>
            lector.Read() && lector.GetInt32(0) == id && lector.GetBoolean(4) == inventario &&
            lector.GetBoolean(5) == precios;
        Comprobar(Faltan(5, false, true) && Faltan(6, true, false) && Faltan(7, true, true) &&
            !lector.Read() && productos.RegresarProductoBuscarPorNombre("Sin precio").Count == 0,
            "T23 el diagnóstico identifica ambos faltantes sin hacerlos vendibles");
    }
}
