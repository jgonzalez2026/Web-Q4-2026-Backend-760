using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

// controlador de reportes para el dashboard del admin
// todos los endpoints aceptan filtros opcionales:
//   career = carrera, companyId = empresa, from y to = rango de fechas
[ApiController]
[Route("api/reports")]
[Authorize(Roles = "admin")]
public class ReportsController : ControllerBase
{
    private readonly FirebaseService _firebaseService;

    public ReportsController(FirebaseService firebaseService)
    {
        _firebaseService = firebaseService;
    }
    // get api/reports/dashboard
    // totales para las tarjetas del dashboard datos para los graficos
    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard(string career = "", string companyId = "", DateTime? from = null, DateTime? to = null)
    {
        // traemos todas las colecciones que necesitamos
        var positions = await GetPositions(career, companyId, from, to);
        var applications = await GetApplications(career, companyId, from, to);
        var internships = await GetInternships(career, companyId, from, to);
        var students = await GetStudents(career);

        //       Las _PLAZAS_
        int plazasPublicadas = 0;
        int plazasOcupadas = 0;
        int plazasVacantes = 0;
        int cuposTotales = 0;
        int cuposOcupados = 0;

        foreach (var p in positions)
        {
            if (p.Status == "publicada")
            {
                plazasPublicadas++;
            }

            // ocupada = ya no tiene cupos libres
            if (p.AvailableSlots == 0)
            {
                plazasOcupadas++;
            }

            // vacante = publicada y todavia con cupos
            if (p.Status == "publicada" && p.AvailableSlots > 0)
            {
                plazasVacantes++;
            }

            cuposTotales = cuposTotales + p.Slots;
            cuposOcupados = cuposOcupados + (p.Slots - p.AvailableSlots);
        }

        //  Los _ESTUDIANTES_
        int habilitados = 0;
        int colocados = 0;
        int sinColocar = 0;

        foreach (var s in students)
        {
            if (s.IsEnabledForInternship == false)
            {
                continue;
            }

            habilitados++;

            // revisamos si el estudiante tiene alguna practica
            bool tienePractica = false;
            foreach (var i in internships)
            {
                if (i.StudentId == s.Id)
                {
                    tienePractica = true;
                    break;
                }
            }

            if (tienePractica)
            {
                colocados++;
            }
            else
            {
                sinColocar++;
            }
        }

        // tasa de colocacion en porcentaje
        double tasaColocacion = 0;
        if (habilitados > 0)
        {
            tasaColocacion = Math.Round((double)colocados / habilitados * 100, 2);
        }

        // El_TIEMPO PROMEDIO_
        // osea dias promedio desde que el estudiante postulo hasta que empezo la practica
        double sumaDias = 0;
        int cantidad = 0;
        foreach (var i in internships)
        {
            foreach (var a in applications)
            {
                if (a.StudentId == i.StudentId && a.PositionId == i.PositionId && a.Status == "aceptada")
                {
                    sumaDias = sumaDias + (i.StartDate - a.CreatedAt).TotalDays;
                    cantidad++;
                    break;
                }
            }
        }

        double tiempoPromedioDias = 0;
        if (cantidad > 0)
        {
            tiempoPromedioDias = Math.Round(sumaDias / cantidad, 1);
        }

        //       GRAFICO DE BARRAS:plazas por carrera
        var plazasPorCarrera = new Dictionary<string, int>();
        foreach (var p in positions)
        {
            if (plazasPorCarrera.ContainsKey(p.Career))
            {
                plazasPorCarrera[p.Career] = plazasPorCarrera[p.Career] + 1;
            }
            else
            {
                plazasPorCarrera[p.Career] = 1;
            }
        }

        //        GRAFICO CIRCULAR:postulaciones por estado
        var postulacionesPorEstado = new Dictionary<string, int>();
        foreach (var a in applications)
        {
            if (postulacionesPorEstado.ContainsKey(a.Status))
            {
                postulacionesPorEstado[a.Status] = postulacionesPorEstado[a.Status] + 1;
            }
            else
            {
                postulacionesPorEstado[a.Status] = 1;
            }
        }

        //         GRAFICO CIRCULAR:estudiante por estado
        int enPractica = 0;
        int finalizados = 0;
        foreach (var i in internships)
        {
            if (i.Status == "en curso")
            {
                enPractica++;
            }
            if (i.Status == "finalizada")
            {
                finalizados++;
            }
        }

        var estudiantesPorEstado = new Dictionary<string, int>();
        estudiantesPorEstado["sin colocar"] = sinColocar;
        estudiantesPorEstado["en practica"] = enPractica;
        estudiantesPorEstado["finalizada"] = finalizados;

        return Ok(new
        {
            plazas = new
            {
                publicadas = plazasPublicadas,
                ocupadas = plazasOcupadas,
                vacantes = plazasVacantes,
                cuposTotales = cuposTotales,
                cuposOcupados = cuposOcupados
            },
            estudiantes = new
            {
                habilitados = habilitados,
                colocados = colocados,
                sinColocar = sinColocar
            },
            tasaColocacion = tasaColocacion,
            tiempoPromedioDias = tiempoPromedioDias,
            plazasPorCarrera = plazasPorCarrera,
            postulacionesPorEstado = postulacionesPorEstado,
            estudiantesPorEstado = estudiantesPorEstado
        });
    }
    
    // cuantas plazas, postulaciones y colocaciones hubo por semana o por mes
    [HttpGet("trends")]
    public async Task<IActionResult> GetTrends(string type = "mes", string career = "", string companyId = "", DateTime? from = null, DateTime? to = null)
    {
        var positions = await GetPositions(career, companyId, from, to);
        var applications = await GetApplications(career, companyId, from, to);
        var internships = await GetInternships(career, companyId, from, to);

        // en cada diccionario la llave es el periodo 
        var plazas = new Dictionary<string, int>();
        var postulaciones = new Dictionary<string, int>();
        var colocaciones = new Dictionary<string, int>();

        foreach (var p in positions)
        {
            string periodo = GetPeriodo(p.CreatedAt, type);
            if (plazas.ContainsKey(periodo))
                plazas[periodo]++;
            else
                plazas[periodo] = 1;
        }

        foreach (var a in applications)
        {
            string periodo = GetPeriodo(a.CreatedAt, type);
            if (postulaciones.ContainsKey(periodo))
                postulaciones[periodo]++;
            else
                postulaciones[periodo] = 1;
        }

        foreach (var i in internships)
        {
            string periodo = GetPeriodo(i.StartDate, type);
            if (colocaciones.ContainsKey(periodo))
                colocaciones[periodo]++;
            else
                colocaciones[periodo] = 1;
        }

        // juntamos todos los periodos que aparecen
        var todosLosPeriodos = new List<string>();
        foreach (var key in plazas.Keys)
        {
            if (todosLosPeriodos.Contains(key) == false) todosLosPeriodos.Add(key);
        }
        foreach (var key in postulaciones.Keys)
        {
            if (todosLosPeriodos.Contains(key) == false) todosLosPeriodos.Add(key);
        }
        foreach (var key in colocaciones.Keys)
        {
            if (todosLosPeriodos.Contains(key) == false) todosLosPeriodos.Add(key);
        }

        
        todosLosPeriodos.Sort();

        var resultado = new List<object>();
        foreach (var periodo in todosLosPeriodos)
        {
            int cantPlazas = 0;
            int cantPostulaciones = 0;
            int cantColocaciones = 0;

            if (plazas.ContainsKey(periodo)) cantPlazas = plazas[periodo];
            if (postulaciones.ContainsKey(periodo)) cantPostulaciones = postulaciones[periodo];
            if (colocaciones.ContainsKey(periodo)) cantColocaciones = colocaciones[periodo];

            resultado.Add(new
            {
                periodo = periodo,
                plazas = cantPlazas,
                postulaciones = cantPostulaciones,
                colocaciones = cantColocaciones
            });
        }

        return Ok(resultado);
    }

    
    // get api/reports/positions-table
    // tabla con todas las plazas y sus datos
 
    [HttpGet("positions-table")]
    public async Task<IActionResult> GetPositionsTable(string career = "", string companyId = "", DateTime? from = null, DateTime? to = null)
    {
        var positions = await GetPositions(career, companyId, from, to);
        var applications = await GetApplications(career, companyId, null, null);
        var companiesSnapshot = await _firebaseService.GetCollection("Companies").GetSnapshotAsync();

        var nombresEmpresas = new Dictionary<string, string>();
        foreach (var doc in companiesSnapshot.Documents)
        {
            var company = doc.ConvertTo<Company>();
            nombresEmpresas[company.Id] = company.Name;
        }

        var tabla = new List<object>();
        foreach (var p in positions)
        {
            int cantidadPostulaciones = 0;
            foreach (var a in applications)
            {
                if (a.PositionId == p.Id)
                {
                    cantidadPostulaciones++;
                }
            }

            string empresa = "";
            if (nombresEmpresas.ContainsKey(p.CompanyId))
            {
                empresa = nombresEmpresas[p.CompanyId];
            }

            tabla.Add(new
            {
                id = p.Id,
                empresa = empresa,
                puesto = p.Title,
                carrera = p.Career,
                modalidad = p.Modality,
                cupos = p.Slots,
                cuposLibres = p.AvailableSlots,
                postulaciones = cantidadPostulaciones,
                estado = p.Status,
                fecha = p.CreatedAt
            });
        }

        return Ok(tabla);
    }
    
    // ================ FUNCIONES DE AYUDA =================
    
    // devuelve el periodo de una fecha
    private string GetPeriodo(DateTime fecha, string type)
    {
        if (type == "semana")
        {
            int semana = ISOWeek.GetWeekOfYear(fecha);
            int anio = ISOWeek.GetYear(fecha);
            // le ponemos un 0 adelante para que se ordene bien 
            return anio + "-S" + semana.ToString("00");
        }

        return fecha.ToString("yyyy-MM");
    }

    // revisa si una fecha esta dentro del rango que mandaron
    private bool EstaEnRango(DateTime fecha, DateTime? from, DateTime? to)
    {
        if (from != null && fecha < from.Value)
        {
            return false;
        }

        // le sumamos un dia al "to" para que incluya todo ese dia
        if (to != null && fecha >= to.Value.AddDays(1))
        {
            return false;
        }

        return true;
    }

    // trae las plazas aplicando los filtros
    private async Task<List<Position>> GetPositions(string career, string companyId, DateTime? from, DateTime? to)
    {
        var snapshot = await _firebaseService.GetCollection("Positions").GetSnapshotAsync();

        var lista = new List<Position>();
        foreach (var doc in snapshot.Documents)
        {
            var p = doc.ConvertTo<Position>();

            if (career != "" && p.Career != career) continue;
            if (companyId != "" && p.CompanyId != companyId) continue;
            if (EstaEnRango(p.CreatedAt, from, to) == false) continue;

            lista.Add(p);
        }

        return lista;
    }

    // trae las postulaciones aplicando los filtros
    // para filtrar por carrera usamos la carrera de la plaza
    private async Task<List<Application>> GetApplications(string career, string companyId, DateTime? from, DateTime? to)
    {
        var snapshot = await _firebaseService.GetCollection("Applications").GetSnapshotAsync();

        // si hay filtro de carrera necesitamos saber la carrera de cada plaza
        var carrerasPlazas = await GetCarrerasDePlazas();

        var lista = new List<Application>();
        foreach (var doc in snapshot.Documents)
        {
            var a = doc.ConvertTo<Application>();

            if (companyId != "" && a.CompanyId != companyId) continue;
            if (EstaEnRango(a.CreatedAt, from, to) == false) continue;

            if (career != "")
            {
                if (carrerasPlazas.ContainsKey(a.PositionId) == false) continue;
                if (carrerasPlazas[a.PositionId] != career) continue;
            }

            lista.Add(a);
        }

        return lista;
    }

    // trae las practicas aplicando los filtros
    private async Task<List<Internship>> GetInternships(string career, string companyId, DateTime? from, DateTime? to)
    {
        var snapshot = await _firebaseService.GetCollection("Internships").GetSnapshotAsync();
        var carrerasPlazas = await GetCarrerasDePlazas();

        var lista = new List<Internship>();
        foreach (var doc in snapshot.Documents)
        {
            var i = doc.ConvertTo<Internship>();

            if (companyId != "" && i.CompanyId != companyId) continue;
            if (EstaEnRango(i.StartDate, from, to) == false) continue;

            if (career != "")
            {
                if (carrerasPlazas.ContainsKey(i.PositionId) == false) continue;
                if (carrerasPlazas[i.PositionId] != career) continue;
            }

            lista.Add(i);
        }

        return lista;
    }

    // trae los estudiantes ademas se puede filtrar por carrera
    private async Task<List<User>> GetStudents(string career)
    {
        var snapshot = await _firebaseService.GetCollection("Users")
            .WhereEqualTo("Role", "estudiante")
            .GetSnapshotAsync();

        var lista = new List<User>();
        foreach (var doc in snapshot.Documents)
        {
            var u = doc.ConvertTo<User>();

            if (career != "" && u.Career != career) continue;

            lista.Add(u);
        }

        return lista;
    }

    // devuelve un diccionario con: id de la plaza -> carrera
    private async Task<Dictionary<string, string>> GetCarrerasDePlazas()
    {
        var snapshot = await _firebaseService.GetCollection("Positions").GetSnapshotAsync();

        var carreras = new Dictionary<string, string>();
        foreach (var doc in snapshot.Documents)
        {
            var p = doc.ConvertTo<Position>();
            carreras[p.Id] = p.Career;
        }

        return carreras;
    }
}
