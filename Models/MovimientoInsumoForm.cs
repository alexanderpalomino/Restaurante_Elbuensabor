namespace ElBuenSabor.Models
{
    public class MovimientoInsumoForm
    {
        public long InsumoId { get; set; }
        public string Tipo { get; set; } = "ENTRADA";
        public decimal Cantidad { get; set; }
        public string Motivo { get; set; }
    }
}
