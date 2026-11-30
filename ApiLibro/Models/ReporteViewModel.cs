using System;
using System.Collections.Generic;

namespace ApiLibro.Models
{
    // Datos ya procesados en el servidor que se envían a la vista Razor
    public class ReporteViewModel
    {
        public string Administrador { get; set; }
        public DateTime Generado { get; set; }

        // Indicadores de ventas
        public int TotalVentas { get; set; }
        public decimal Ingresos { get; set; }
        public decimal TicketPromedio { get; set; }
        public int LibrosVendidos { get; set; }

        // Indicadores de inventario
        public int TotalTitulos { get; set; }
        public int UnidadesInventario { get; set; }
        public decimal ValorInventario { get; set; }
        public int StockBajo { get; set; }
        public int Agotados { get; set; }

        public List<VentaMes> VentasPorMes { get; set; } = new List<VentaMes>();
        public List<LibroVendido> MasVendidos { get; set; } = new List<LibroVendido>();
        public List<InventarioItem> Inventario { get; set; } = new List<InventarioItem>();
        public List<VentaReciente> UltimasVentas { get; set; } = new List<VentaReciente>();
    }

    public class VentaMes
    {
        public int Anio { get; set; }
        public int Mes { get; set; }
        public string Etiqueta { get; set; }
        public int Ventas { get; set; }
        public decimal Total { get; set; }
        public int Porcentaje { get; set; }   // ancho de la barra (0-100)
    }

    public class LibroVendido
    {
        public string Titulo { get; set; }
        public string Autor { get; set; }
        public int Unidades { get; set; }
        public decimal Ingresos { get; set; }
        public int Porcentaje { get; set; }
    }

    public class InventarioItem
    {
        public string Titulo { get; set; }
        public string Autor { get; set; }
        public decimal Precio { get; set; }
        public int Stock { get; set; }
        public string Imagen { get; set; }
        public decimal Valor { get; set; }
        public string Estado { get; set; }       // Disponible / Stock bajo / Agotado
        public string EstadoClase { get; set; }  // clase CSS
    }

    public class VentaReciente
    {
        public int Id { get; set; }
        public int CompraId { get; set; }
        public string Usuario { get; set; }
        public DateTime Fecha { get; set; }
        public decimal Total { get; set; }
    }
}
