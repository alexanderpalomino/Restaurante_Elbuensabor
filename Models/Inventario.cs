using Microsoft.Data.SqlClient;

namespace ElBuenSabor.Models
{
    public static class Inventario
    {
        private class Requerimiento
        {
            public long InsumoId { get; set; }
            public string Nombre { get; set; }
            public decimal Stock { get; set; }
            public decimal Cantidad { get; set; }
        }

        private static decimal Redondear(decimal valor)
        {
            return Math.Round(valor, 3, MidpointRounding.AwayFromZero);
        }

        private static List<Requerimiento> LeerRequerimientos(SqlConnection con, SqlTransaction tx, long pedidoId, long? detalleDesdeId)
        {
            var lista = new List<Requerimiento>();
            SqlCommand cmd = new SqlCommand(
                "SELECT i.id, i.nombre, i.stock_actual, req.cantidad " +
                "FROM insumo i WITH (UPDLOCK, HOLDLOCK) " +
                "INNER JOIN (SELECT pi.insumo_id, SUM(pi.cantidad * d.cantidad) AS cantidad " +
                "FROM pedido_plato d INNER JOIN plato_insumo pi ON pi.plato_id=d.plato_id " +
                "WHERE d.pedido_id=@P AND (@Desde < 0 OR d.id > @Desde) " +
                "GROUP BY pi.insumo_id) req ON req.insumo_id=i.id", con, tx);
            cmd.Parameters.AddWithValue("@P", pedidoId);
            cmd.Parameters.AddWithValue("@Desde", detalleDesdeId.HasValue ? detalleDesdeId.Value : -1);
            SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                lista.Add(new Requerimiento
                {
                    InsumoId = (long)r["id"],
                    Nombre = r["nombre"].ToString(),
                    Stock = Convert.ToDecimal(r["stock_actual"]),
                    Cantidad = Redondear(Convert.ToDecimal(r["cantidad"]))
                });
            }
            r.Close();
            return lista;
        }

        public static bool ConsumirPedido(SqlConnection con, SqlTransaction tx, long pedidoId, long usuarioId, out string error, long? detalleDesdeId = null)
        {
            error = null;
            var requerimientos = LeerRequerimientos(con, tx, pedidoId, detalleDesdeId);
            if (requerimientos.Count == 0) return true;

            foreach (var req in requerimientos)
            {
                if (req.Cantidad <= 0) continue;
                if (req.Cantidad > req.Stock)
                {
                    error = "Stock insuficiente de " + req.Nombre + ". Requerido: " + req.Cantidad.ToString("0.000") +
                            ", disponible: " + req.Stock.ToString("0.000") + ".";
                    return false;
                }
            }

            long usuario = Insumo.UsuarioMovimiento(con, tx, usuarioId);
            foreach (var req in requerimientos)
            {
                if (req.Cantidad <= 0) continue;
                SqlCommand actualizar = new SqlCommand(
                    "UPDATE insumo SET stock_actual = stock_actual - @C WHERE id=@Id", con, tx);
                actualizar.Parameters.AddWithValue("@C", req.Cantidad);
                actualizar.Parameters.AddWithValue("@Id", req.InsumoId);
                actualizar.ExecuteNonQuery();

                SqlCommand mov = new SqlCommand(
                    "INSERT INTO movimiento_inventario (insumo_id, tipo, cantidad, usuario_id, motivo) " +
                    "VALUES (@I, 'SALIDA', @C, @U, @M)", con, tx);
                mov.Parameters.AddWithValue("@I", req.InsumoId);
                mov.Parameters.AddWithValue("@C", req.Cantidad);
                mov.Parameters.AddWithValue("@U", usuario);
                mov.Parameters.AddWithValue("@M", "Consumo del pedido PED-" + pedidoId);
                mov.ExecuteNonQuery();
            }
            return true;
        }

        public static void DevolverPedido(SqlConnection con, SqlTransaction tx, long pedidoId, long usuarioId)
        {
            var requerimientos = LeerRequerimientos(con, tx, pedidoId, null);
            if (requerimientos.Count == 0) return;

            long usuario = Insumo.UsuarioMovimiento(con, tx, usuarioId);
            foreach (var req in requerimientos)
            {
                if (req.Cantidad <= 0) continue;
                SqlCommand actualizar = new SqlCommand(
                    "UPDATE insumo SET stock_actual = stock_actual + @C WHERE id=@Id", con, tx);
                actualizar.Parameters.AddWithValue("@C", req.Cantidad);
                actualizar.Parameters.AddWithValue("@Id", req.InsumoId);
                actualizar.ExecuteNonQuery();

                SqlCommand mov = new SqlCommand(
                    "INSERT INTO movimiento_inventario (insumo_id, tipo, cantidad, usuario_id, motivo) " +
                    "VALUES (@I, 'ENTRADA', @C, @U, @M)", con, tx);
                mov.Parameters.AddWithValue("@I", req.InsumoId);
                mov.Parameters.AddWithValue("@C", req.Cantidad);
                mov.Parameters.AddWithValue("@U", usuario);
                mov.Parameters.AddWithValue("@M", "Devolución por cancelación del pedido PED-" + pedidoId);
                mov.ExecuteNonQuery();
            }
        }
    }
}
