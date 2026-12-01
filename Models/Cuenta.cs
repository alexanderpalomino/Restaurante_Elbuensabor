using Microsoft.Data.SqlClient;

namespace ElBuenSabor.Models
{
    public class Cuenta
    {
        public const decimal TasaIgv = 0.18m;
        public static readonly string[] MetodosPago = { "EFECTIVO", "YAPE_PLIN", "TARJETA_POS" };

        public long MesaId { get; set; }
        public int MesaNumero { get; set; }
        public int CantidadPedidos { get; set; }
        public decimal Subtotal { get; set; }
        public long? PromocionId { get; set; }
        public string PromocionNombre { get; set; }
        public decimal Descuento { get; set; }
        public List<Pedido> Pedidos { get; set; } = new List<Pedido>();

        public decimal BaseImponible { get { return Math.Max(0, Subtotal - Descuento); } }
        public decimal Igv { get { return Math.Round(BaseImponible * TasaIgv, 2, MidpointRounding.AwayFromZero); } }
        public decimal Total { get { return BaseImponible + Igv; } }

        public static List<Cuenta> ObtenerPendientes()
        {
            var lista = new List<Cuenta>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "SELECT m.id, m.numero, SUM(p.total) AS subtotal, COUNT(*) AS pedidos " +
                    "FROM pedido p INNER JOIN mesa m ON p.mesa_id = m.id " +
                    "WHERE p.estado = 'ENTREGADO' AND p.pago_id IS NULL " +
                    "AND NOT EXISTS (SELECT 1 FROM pedido x WHERE x.mesa_id=m.id AND x.estado IN ('PENDIENTE','EN_PREPARACION','LISTO')) " +
                    "GROUP BY m.id, m.numero ORDER BY m.numero", con);
                SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    lista.Add(new Cuenta
                    {
                        MesaId = (long)reader["id"],
                        MesaNumero = (int)reader["numero"],
                        Subtotal = (decimal)reader["subtotal"],
                        CantidadPedidos = (int)reader["pedidos"]
                    });
                }
            }
            return lista;
        }

        public static Cuenta ObtenerPorMesa(long mesaId, long? promocionId = null)
        {
            Cuenta cuenta = null;
            var ids = new List<long>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand mesa = new SqlCommand("SELECT id, numero FROM mesa WHERE id=@Id", con);
                mesa.Parameters.AddWithValue("@Id", mesaId);
                SqlDataReader r = mesa.ExecuteReader();
                if (r.Read()) cuenta = new Cuenta { MesaId = (long)r["id"], MesaNumero = (int)r["numero"] };
                r.Close();
                if (cuenta == null) return null;
                if (HayPedidosSinEntregar(mesaId, con, null)) return cuenta;

                SqlCommand pedidos = new SqlCommand("SELECT id FROM pedido WHERE mesa_id=@Id AND estado='ENTREGADO' AND pago_id IS NULL ORDER BY id", con);
                pedidos.Parameters.AddWithValue("@Id", mesaId);
                r = pedidos.ExecuteReader();
                while (r.Read()) ids.Add((long)r["id"]);
                r.Close();
            }
            foreach (long id in ids)
            {
                var p = Pedido.ObtenerPorId(id);
                if (p != null) cuenta.Pedidos.Add(p);
            }
            cuenta.CantidadPedidos = cuenta.Pedidos.Count;
            cuenta.Subtotal = cuenta.Pedidos.Sum(p => p.Total);
            if (promocionId.HasValue && promocionId.Value > 0)
            {
                var promo = Promocion.ObtenerPorId(promocionId.Value);
                if (promo != null && promo.Vigente)
                {
                    cuenta.PromocionId = promo.Id;
                    cuenta.PromocionNombre = promo.Nombre;
                    cuenta.Descuento = Promocion.CalcularDescuento(promo.Tipo, promo.Valor, cuenta.Subtotal);
                }
            }
            return cuenta;
        }

        private static bool HayPedidosSinEntregar(long mesaId, SqlConnection con, SqlTransaction tx)
        {
            using var cmd = new SqlCommand("SELECT COUNT(*) FROM pedido WHERE mesa_id=@M AND estado IN ('PENDIENTE','EN_PREPARACION','LISTO')", con, tx);
            cmd.Parameters.AddWithValue("@M", mesaId);
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        public static bool RegistrarPago(long mesaId, List<PagoDetalle> pagos, long cajeroId, long cajaSesionId, long? promocionId, string pedidosEsperados, out string error)
        {
            error = null;
            if (pagos == null || pagos.Count == 0)
            {
                error = "Agrega al menos un método de pago.";
                return false;
            }

            var items = new List<PagoDetalle>();
            foreach (var item in pagos)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Metodo)) continue;
                string metodo = item.Metodo.Trim().ToUpperInvariant();
                if (!MetodosPago.Contains(metodo))
                {
                    error = "Selecciona un método de pago válido.";
                    return false;
                }
                decimal monto = Math.Round(item.Monto, 2, MidpointRounding.AwayFromZero);
                if (monto <= 0)
                {
                    error = "Cada método de pago debe tener un monto mayor que cero.";
                    return false;
                }
                items.Add(new PagoDetalle
                {
                    Metodo = metodo,
                    Monto = monto,
                    Referencia = string.IsNullOrWhiteSpace(item.Referencia) ? null : item.Referencia.Trim()
                });
            }

            if (items.Count == 0)
            {
                error = "Agrega al menos un método de pago.";
                return false;
            }

            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlTransaction tx = con.BeginTransaction();
                try
                {
                    SqlCommand sesion = new SqlCommand(
                        "SELECT COUNT(*) FROM caja_sesion WHERE id=@S AND cajero_id=@C AND fecha_cierre IS NULL", con, tx);
                    sesion.Parameters.AddWithValue("@S", cajaSesionId);
                    sesion.Parameters.AddWithValue("@C", cajeroId);
                    if (Convert.ToInt32(sesion.ExecuteScalar()) == 0)
                    {
                        tx.Rollback();
                        error = "Abre la caja antes de registrar cobros.";
                        return false;
                    }

                    using (var bloqueo = new SqlCommand("SELECT id FROM mesa WITH (UPDLOCK, HOLDLOCK) WHERE id=@M", con, tx))
                    {
                        bloqueo.Parameters.AddWithValue("@M", mesaId);
                        if (bloqueo.ExecuteScalar() == null)
                        {
                            tx.Rollback(); error = "La mesa no existe."; return false;
                        }
                    }
                    if (HayPedidosSinEntregar(mesaId, con, tx))
                    {
                        tx.Rollback(); error = "Entrega todos los pedidos de la mesa antes de cobrar la cuenta."; return false;
                    }
                    SqlCommand suma = new SqlCommand("SELECT ISNULL(SUM(total),0) FROM pedido WHERE mesa_id=@M AND estado='ENTREGADO' AND pago_id IS NULL", con, tx);
                    suma.Parameters.AddWithValue("@M", mesaId);
                    decimal subtotal = Convert.ToDecimal(suma.ExecuteScalar());
                    if (subtotal <= 0)
                    {
                        tx.Rollback();
                        error = "La mesa no tiene pedidos entregados por cobrar.";
                        return false;
                    }

                    var idsActuales = new List<long>();
                    using (var consulta = new SqlCommand("SELECT id FROM pedido WITH (UPDLOCK, HOLDLOCK) WHERE mesa_id=@M AND estado='ENTREGADO' AND pago_id IS NULL ORDER BY id", con, tx))
                    {
                        consulta.Parameters.AddWithValue("@M", mesaId);
                        using var lector = consulta.ExecuteReader();
                        while (lector.Read()) idsActuales.Add(lector.GetInt64(0));
                    }
                    if (string.Join(",", idsActuales) != pedidosEsperados)
                    {
                        tx.Rollback(); error = "La cuenta cambió. Revisa los pedidos y confirma el importe actualizado."; return false;
                    }
                    long? promocionAplicada = null;
                    decimal descuento = 0;
                    if (promocionId.HasValue && promocionId.Value > 0)
                    {
                        var promo = Promocion.ObtenerPorId(promocionId.Value, con, tx);
                        if (promo == null || !promo.Vigente)
                        {
                            tx.Rollback();
                            error = "La promoción seleccionada no está disponible.";
                            return false;
                        }
                        promocionAplicada = promo.Id;
                        descuento = Promocion.CalcularDescuento(promo.Tipo, promo.Valor, subtotal);
                    }

                    var cuenta = new Cuenta { Subtotal = subtotal, Descuento = descuento };
                    decimal total = cuenta.Total;
                    if (total <= 0)
                    {
                        tx.Rollback();
                        error = "La promoción cubre toda la cuenta. El sistema requiere un importe positivo; selecciona otra promoción.";
                        return false;
                    }
                    decimal sumaMetodos = items.Sum(i => i.Monto);
                    bool soloEfectivo = items.Count == 1 && items[0].Metodo == "EFECTIVO";

                    if (soloEfectivo)
                    {
                        if (sumaMetodos < total)
                        {
                            tx.Rollback();
                            error = "El monto recibido (S/ " + sumaMetodos.ToString("0.00") + ") es menor al total a cobrar (S/ " + total.ToString("0.00") + ").";
                            return false;
                        }
                        items[0].Vuelto = Math.Round(sumaMetodos - total, 2, MidpointRounding.AwayFromZero);
                        items[0].Monto = total;
                    }
                    else if (sumaMetodos != total)
                    {
                        tx.Rollback();
                        error = "La suma de los métodos de pago (S/ " + sumaMetodos.ToString("0.00") + ") debe ser igual al total (S/ " + total.ToString("0.00") + ").";
                        return false;
                    }

                    SqlCommand pago = new SqlCommand(
                        "INSERT INTO pago (mesa_id, cajero_id, caja_sesion_id, subtotal, igv, total, promocion_id, descuento) OUTPUT INSERTED.id " +
                        "VALUES (@M, @C, @S, @Sub, @Igv, @Tot, @Promo, @Desc)", con, tx);
                    pago.Parameters.AddWithValue("@M", mesaId);
                    pago.Parameters.AddWithValue("@C", cajeroId);
                    pago.Parameters.AddWithValue("@S", cajaSesionId);
                    pago.Parameters.AddWithValue("@Sub", subtotal);
                    pago.Parameters.AddWithValue("@Igv", cuenta.Igv);
                    pago.Parameters.AddWithValue("@Tot", total);
                    pago.Parameters.AddWithValue("@Promo", Conexion.V(promocionAplicada));
                    pago.Parameters.AddWithValue("@Desc", descuento);
                    long pagoId = Convert.ToInt64(pago.ExecuteScalar());

                    for (int i = 0; i < items.Count; i++)
                    {
                        SqlCommand detalle = new SqlCommand(
                            "INSERT INTO pago_metodo (pago_id, metodo, monto, vuelto, referencia, orden) " +
                            "VALUES (@P, @M, @Mon, @Vue, @Ref, @Ord)", con, tx);
                        detalle.Parameters.AddWithValue("@P", pagoId);
                        detalle.Parameters.AddWithValue("@M", items[i].Metodo);
                        detalle.Parameters.AddWithValue("@Mon", items[i].Monto);
                        detalle.Parameters.AddWithValue("@Vue", items[i].Vuelto);
                        detalle.Parameters.AddWithValue("@Ref", Conexion.V(items[i].Referencia));
                        detalle.Parameters.AddWithValue("@Ord", i + 1);
                        detalle.ExecuteNonQuery();
                    }

                    SqlCommand pedidos = new SqlCommand(
                        "UPDATE pedido SET estado='PAGADO', pago_id=@P, fecha_cierre=SYSDATETIME() WHERE mesa_id=@M AND estado='ENTREGADO' AND pago_id IS NULL", con, tx);
                    pedidos.Parameters.AddWithValue("@P", pagoId);
                    pedidos.Parameters.AddWithValue("@M", mesaId);
                    pedidos.ExecuteNonQuery();

                    SqlCommand liberarMesa = new SqlCommand(
                        "UPDATE mesa SET estado='DISPONIBLE' WHERE id=@M AND NOT EXISTS " +
                        "(SELECT 1 FROM pedido WHERE mesa_id=@M AND estado IN ('PENDIENTE','EN_PREPARACION','LISTO','ENTREGADO'))", con, tx);
                    liberarMesa.Parameters.AddWithValue("@M", mesaId);
                    liberarMesa.ExecuteNonQuery();

                    tx.Commit();
                    return true;
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }
    }
}
