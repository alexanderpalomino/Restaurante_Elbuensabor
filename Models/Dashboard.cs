using Microsoft.Data.SqlClient;

namespace ElBuenSabor.Models
{
    public class Dashboard
    {
        public class ItemResumen
        {
            public string Nombre { get; set; }
            public int Cantidad { get; set; }
            public decimal Total { get; set; }
        }

        public class Contadores
        {
            public int Cocina { get; set; }
            public int Listos { get; set; }
            public int Caja { get; set; }
            public int MesasOcupadas { get; set; }
            public int StockBajo { get; set; }
            public int Incidentes { get; set; }
        }

        public int TotalMesas { get; set; }
        public int MesasDisponibles { get; set; }
        public int MesasOcupadas { get; set; }
        public int MesasReservadas { get; set; }

        public int PedidosActivos { get; set; }
        public int PedidosPendientes { get; set; }
        public int PedidosEnPreparacion { get; set; }
        public int PedidosListos { get; set; }
        public int PedidosHoy { get; set; }

        public int CuentasPendientes { get; set; }
        public decimal MontoPorCobrar { get; set; }
        public decimal VentasHoy { get; set; }
        public int VentasHoyCantidad { get; set; }

        public List<Pedido> UltimosPedidos { get; set; } = new List<Pedido>();
        public List<Pedido> ListosParaEntregar { get; set; } = new List<Pedido>();
        public List<Cuenta> Cuentas { get; set; } = new List<Cuenta>();
        public List<ItemResumen> PlatosDelDia { get; set; } = new List<ItemResumen>();
        public List<Insumo> StockBajo { get; set; } = new List<Insumo>();
        public List<Promocion> PromocionesActivas { get; set; } = new List<Promocion>();

        public static Dashboard Obtener()
        {
            var d = new Dashboard();
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();

                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT ISNULL(COUNT(*),0) AS total, " +
                        "ISNULL(SUM(CASE WHEN estado='DISPONIBLE' THEN 1 ELSE 0 END),0) AS disp, " +
                        "ISNULL(SUM(CASE WHEN estado='OCUPADA' THEN 1 ELSE 0 END),0) AS occ, " +
                        "ISNULL(SUM(CASE WHEN estado='RESERVADA' THEN 1 ELSE 0 END),0) AS res " +
                        "FROM mesa", con))
                    using (SqlDataReader r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            d.TotalMesas = Convert.ToInt32(r["total"]);
                            d.MesasDisponibles = Convert.ToInt32(r["disp"]);
                            d.MesasOcupadas = Convert.ToInt32(r["occ"]);
                            d.MesasReservadas = Convert.ToInt32(r["res"]);
                        }
                    }

                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT ISNULL(SUM(CASE WHEN estado IN ('PENDIENTE','EN_PREPARACION','LISTO','ENTREGADO') THEN 1 ELSE 0 END),0) AS activos, " +
                        "ISNULL(SUM(CASE WHEN estado='PENDIENTE' THEN 1 ELSE 0 END),0) AS pend, " +
                        "ISNULL(SUM(CASE WHEN estado='EN_PREPARACION' THEN 1 ELSE 0 END),0) AS prep, " +
                        "ISNULL(SUM(CASE WHEN estado='LISTO' THEN 1 ELSE 0 END),0) AS listo, " +
                        "ISNULL(SUM(CASE WHEN CAST(fecha_creacion AS DATE)=CAST(SYSDATETIME() AS DATE) THEN 1 ELSE 0 END),0) AS hoy " +
                        "FROM pedido", con))
                    using (SqlDataReader r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            d.PedidosActivos = Convert.ToInt32(r["activos"]);
                            d.PedidosPendientes = Convert.ToInt32(r["pend"]);
                            d.PedidosEnPreparacion = Convert.ToInt32(r["prep"]);
                            d.PedidosListos = Convert.ToInt32(r["listo"]);
                            d.PedidosHoy = Convert.ToInt32(r["hoy"]);
                        }
                    }

                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT ISNULL(SUM(total),0) AS total, COUNT(*) AS cantidad FROM pago WHERE CAST(fecha AS DATE)=CAST(SYSDATETIME() AS DATE)", con))
                    using (SqlDataReader r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            d.VentasHoy = Convert.ToDecimal(r["total"]);
                            d.VentasHoyCantidad = Convert.ToInt32(r["cantidad"]);
                        }
                    }

                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT TOP 5 pl.nombre, SUM(pp.cantidad) AS cantidad, SUM(pp.subtotal) AS total " +
                        "FROM pedido_plato pp INNER JOIN pedido p ON pp.pedido_id=p.id " +
                        "INNER JOIN plato pl ON pp.plato_id=pl.id " +
                        "WHERE CAST(p.fecha_creacion AS DATE)=CAST(SYSDATETIME() AS DATE) AND p.estado<>'CANCELADO' " +
                        "GROUP BY pl.nombre ORDER BY SUM(pp.cantidad) DESC", con))
                    using (SqlDataReader r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            d.PlatosDelDia.Add(new ItemResumen
                            {
                                Nombre = r["nombre"].ToString(),
                                Cantidad = Convert.ToInt32(r["cantidad"]),
                                Total = Convert.ToDecimal(r["total"])
                            });
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                d.Cuentas = Cuenta.ObtenerPendientes();
                d.CuentasPendientes = d.Cuentas.Count;
                d.MontoPorCobrar = d.Cuentas.Sum(c => c.Total);
                d.UltimosPedidos = Pedido.ObtenerTodos("", "", null).Take(6).ToList();
                d.ListosParaEntregar = Pedido.ObtenerTodos("", "LISTO", null);
                d.StockBajo = Insumo.ObtenerStockBajo();
                d.PromocionesActivas = Promocion.ObtenerActivas();
            }
            catch
            {
            }

            return d;
        }

        public static Contadores ObtenerContadores()
        {
            var c = new Contadores();
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT " +
                        "(SELECT ISNULL(COUNT(*),0) FROM pedido WHERE estado IN ('PENDIENTE','EN_PREPARACION')) AS cocina, " +
                        "(SELECT ISNULL(COUNT(*),0) FROM pedido WHERE estado='LISTO') AS listos, " +
                        "(SELECT ISNULL(COUNT(*),0) FROM pedido WHERE estado='ENTREGADO' AND pago_id IS NULL) AS caja, " +
                        "(SELECT ISNULL(COUNT(*),0) FROM mesa WHERE estado='OCUPADA') AS mesas", con))
                    using (SqlDataReader r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            c.Cocina = Convert.ToInt32(r["cocina"]);
                            c.Listos = Convert.ToInt32(r["listos"]);
                            c.Caja = Convert.ToInt32(r["caja"]);
                            c.MesasOcupadas = Convert.ToInt32(r["mesas"]);
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    SqlCommand cmd = new SqlCommand(
                        "SELECT ISNULL(COUNT(*),0) FROM insumo WHERE activo=1 AND stock_actual<=stock_minimo", con);
                    c.StockBajo = Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
            catch
            {
            }

            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    SqlCommand cmd = new SqlCommand(
                        "SELECT ISNULL(COUNT(*),0) FROM incidente WHERE estado IN ('PENDIENTE','EN_PROCESO')", con);
                    c.Incidentes = Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
            catch
            {
            }
            return c;
        }
    }
}
