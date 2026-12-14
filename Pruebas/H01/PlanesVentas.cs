using System;
using System.Data;
using System.Linq;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;
using static MASCOSHOP.Pruebas.H01.Program;

namespace MASCOSHOP.Pruebas.H01;

internal static partial class Integracion
{
    // Solo en LocalDB desechable. Ni el volumen sintético ni el índice pasan al esquema de la aplicación.
    private static void MedirCorte(SqlConnection db)
    {
        using var tx = db.BeginTransaction();
        void Ejecutar(string sql)
        {
            using var cmd = new SqlCommand(sql, db, tx);
            cmd.ExecuteNonQuery();
        }
        Ejecutar("""
            WITH numeros AS (
                SELECT TOP (50000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
                FROM sys.all_objects a CROSS JOIN sys.all_objects b
            )
            INSERT dbo.Ventas (ID, Cantidad, Precio, Ganancia, Fecha, TimeStampUltimaModificacion)
            SELECT 1, 1, 20, 7.5, DATEADD(day, n % 250, CONVERT(date, '20100101')), GETDATE()
            FROM numeros;
            INSERT dbo.ReversionesVenta (VentaId, Folio, Motivo, Operador)
            SELECT VentaId, NEWID(), N'Muestra T23', N'Pruebas'
            FROM dbo.Ventas WHERE Fecha >= '20100101' AND Fecha < '20110101' AND VentaId % 17 = 0;
            """);

        (decimal cantidad, decimal importe, decimal margen) Medir(string etapa)
        {
            using var cmd = new SqlCommand("""
                SET STATISTICS XML ON;
                SELECT COALESCE(SUM(Cantidad),0), COALESCE(SUM(Precio),0), COALESCE(SUM(Ganancia),0)
                FROM dbo.VentasNetas WHERE Fecha = @Fecha OPTION (RECOMPILE);
                SET STATISTICS XML OFF;
                """, db, tx);
            cmd.Parameters.Add("@Fecha", SqlDbType.Date).Value = new DateTime(2010, 3, 1);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) throw new Exception("No se recibió el corte de T23.");
            var totales = (r.GetDecimal(0), r.GetDecimal(1), r.GetDecimal(2));
            if (!r.NextResult() || !r.Read()) throw new Exception("No se recibió el plan de T23.");
            var plan = XDocument.Parse(r.GetString(0));
            XNamespace ns = plan.Root.Name.Namespace;
            long lecturas = plan.Descendants(ns + "RunTimeCountersPerThread")
                .Sum(n => (long?)n.Attribute("ActualLogicalReads") ?? 0);
            string ms = plan.Descendants(ns + "QueryTimeStats").First().Attribute("ElapsedTime").Value;
            var accesos = plan.Descendants(ns + "RelOp").Where(n => n.Elements()
                .Any(h => h.Elements(ns + "Object").Any(o => (string)o.Attribute("Table") == "[Ventas]")))
                .Select(n => (string)n.Attribute("PhysicalOp"));
            Console.WriteLine($"T23 {etapa} | {string.Join(", ", accesos)} | {lecturas} lecturas lógicas | {ms} ms");
            return totales;
        }

        var inicial = Medir("sin índice por fecha");
        Ejecutar("""
            CREATE INDEX IX_T23_Fecha ON dbo.Ventas (Fecha, ID, Cantidad)
                INCLUDE (VentaId, Precio, Ganancia);
            """);
        var final = Medir("con índice por fecha");
        Comprobar(inicial == final && inicial.cantidad is > 0 and < 200 &&
            inicial.importe == inicial.cantidad * 20 && inicial.margen == inicial.cantidad * 7.5m,
            "T23 mismo corte neto antes y después del índice temporal con 50,000 ventas");
        tx.Rollback();
    }
}
