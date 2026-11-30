using ApiLibro.Data;
using ApiLibro.Handlers;
using ApiLibro.Models;
using System;
using System.Globalization;
using System.Linq;
using System.Web.Mvc;

namespace ApiLibro.Controllers
{
    // =====================================================================
    // Controlador MVC (no Web API): genera el HTML en el servidor con Razor.
    // URL: https://localhost:44367/Reportes
    // =====================================================================
    public class ReportesController : Controller
    {
        private const int UmbralStockBajo = 5;

        // GET /Reportes -> sin token no se muestran datos
        [HttpGet]
        public ActionResult Index()
        {
            ViewBag.Mensaje = "Abre este reporte desde la tienda con tu cuenta de administrador (menú «Reporte»).";
            return View("Acceso");
        }

        // POST /Reportes -> la tienda envía el token en un formulario
        [HttpPost]
        public ActionResult Index(string token)
        {
            // 1) Validación de la sesión en el servidor
            var usuario = SesionHelper.ValidarToken(token);
            if (usuario == null)
            {
                ViewBag.Mensaje = "Tu sesión expiró o no es válida. Inicia sesión de nuevo en la tienda.";
                return View("Acceso");
            }
            if (usuario.Rol != "admin")
            {
                ViewBag.Mensaje = "Solo los administradores pueden consultar este reporte.";
                return View("Acceso");
            }

            // 2) Lógica de negocio: se consultan y procesan los datos
            var modelo = ConstruirReporte();
            modelo.Administrador = usuario.Usuario;

            // 3) Se envía al navegador el HTML generado por Views/Reportes/Index.cshtml
            return View(modelo);
        }

        private ReporteViewModel ConstruirReporte()
        {
            var dao = new ReporteDAO();
            var mx = new CultureInfo("es-MX");
            var modelo = new ReporteViewModel { Generado = DateTime.Now };

            // ---------- Ventas ----------
            var resumen = dao.ResumenVentas();
            modelo.TotalVentas = resumen.Item1;
            modelo.Ingresos = resumen.Item2;
            modelo.TicketPromedio = modelo.TotalVentas > 0
                ? Math.Round(modelo.Ingresos / modelo.TotalVentas, 2)
                : 0;
            modelo.LibrosVendidos = dao.LibrosVendidos();

            // ---------- Ventas de los últimos 6 meses (se rellenan los meses sin ventas) ----------
            var inicioMesActual = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var desde = inicioMesActual.AddMonths(-5);
            var porMes = dao.VentasPorMes(desde);

            for (int i = 0; i < 6; i++)
            {
                var mes = desde.AddMonths(i);
                var dato = porMes.FirstOrDefault(m => m.Anio == mes.Year && m.Mes == mes.Month)
                           ?? new VentaMes { Anio = mes.Year, Mes = mes.Month };
                dato.Etiqueta = mx.TextInfo.ToTitleCase(mes.ToString("MMM yyyy", mx).Replace(".", ""));
                modelo.VentasPorMes.Add(dato);
            }
            var maxMes = modelo.VentasPorMes.Max(m => m.Total);
            foreach (var m in modelo.VentasPorMes)
                m.Porcentaje = maxMes > 0 ? (int)Math.Round(m.Total * 100 / maxMes) : 0;

            // ---------- Más vendidos ----------
            modelo.MasVendidos = dao.MasVendidos(5);
            var maxUnidades = modelo.MasVendidos.Any() ? modelo.MasVendidos.Max(l => l.Unidades) : 0;
            foreach (var l in modelo.MasVendidos)
                l.Porcentaje = maxUnidades > 0 ? l.Unidades * 100 / maxUnidades : 0;

            // ---------- Inventario ----------
            var libros = new LibroDAO().GetAll();
            modelo.Inventario = libros
                .Select(l => new InventarioItem
                {
                    Titulo = l.Titulo,
                    Autor = l.Autor,
                    Precio = l.Precio,
                    Stock = l.Stock,
                    Imagen = l.Imagen,
                    Valor = l.Precio * l.Stock,
                    Estado = l.Stock <= 0 ? "Agotado" : l.Stock < UmbralStockBajo ? "Stock bajo" : "Disponible",
                    EstadoClase = l.Stock <= 0 ? "agotado" : l.Stock < UmbralStockBajo ? "bajo" : "ok"
                })
                .OrderBy(i => i.Stock)            // primero lo que urge reabastecer
                .ThenBy(i => i.Titulo)
                .ToList();

            modelo.TotalTitulos = libros.Count;
            modelo.UnidadesInventario = libros.Sum(l => l.Stock);
            modelo.ValorInventario = modelo.Inventario.Sum(i => i.Valor);
            modelo.StockBajo = libros.Count(l => l.Stock > 0 && l.Stock < UmbralStockBajo);
            modelo.Agotados = libros.Count(l => l.Stock <= 0);

            // ---------- Últimas ventas ----------
            modelo.UltimasVentas = dao.UltimasVentas(10);

            return modelo;
        }
    }
}
