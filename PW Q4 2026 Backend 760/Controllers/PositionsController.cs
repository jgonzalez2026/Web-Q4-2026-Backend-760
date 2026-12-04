using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.DTOs;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

// Controlador de plazas para la empresa
// Hecho por: Jorge
// (la busqueda de plazas para el estudiante la hace Isaias en otro controlador)
[ApiController]
[Route("api/positions")]
public class PositionsController : ControllerBase
{
    private readonly FirebaseService _firebaseService;

    public PositionsController(FirebaseService firebaseService)
    {
        _firebaseService = firebaseService;
    }

    // POST api/positions
    // la empresa registra una plaza nueva, queda "pendiente" hasta que el admin la publique
    [Authorize(Roles = "empresa")]
    [HttpPost]
    public async Task<IActionResult> CreatePosition(PositionDto dto)
    {
        // validamos los datos
        string error = ValidarPlaza(dto);
        if (error != "")
        {
            return BadRequest(new { message = error });
        }

        // buscamos la empresa del usuario
        var company = await GetMyCompany();
        if (company == null)
        {
            return BadRequest(new { message = "No tienes una empresa registrada" });
        }

        // solo empresas aprobadas y activas pueden registrar plazas
        if (company.Status != "aprobada")
        {
            return BadRequest(new { message = "Tu empresa todavia no ha sido aprobada por la coordinacion" });
        }

        if (company.IsActive == false)
        {
            return BadRequest(new { message = "Tu empresa esta desactivada" });
        }

        var newDoc = _firebaseService.GetCollection("Positions").Document();

        var position = new Position();
        position.Id = newDoc.Id;
        position.CompanyId = company.Id;
        position.Title = dto.Title;
        position.Career = dto.Career;
        position.Slots = dto.Slots;
        position.AvailableSlots = dto.Slots; // al principio todos los cupos estan libres
        position.Modality = dto.Modality;
        position.Location = dto.Location;
        position.Schedule = dto.Schedule;
        position.Duration = dto.Duration;
        position.Functions = dto.Functions;
        position.Status = "pendiente";
        position.CreatedAt = DateTime.UtcNow;
        position.UpdatedAt = DateTime.UtcNow;

        await newDoc.SetAsync(position);

        return Ok(new { message = "Plaza enviada a revision", id = position.Id });
    }

    // GET api/positions/mine
    // la empresa ve sus plazas con la cantidad de postulaciones
    [Authorize(Roles = "empresa")]
    [HttpGet("mine")]
    public async Task<IActionResult> GetMyPositions()
    {
        var company = await GetMyCompany();
        if (company == null)
        {
            return BadRequest(new { message = "No tienes una empresa registrada" });
        }

        var positionsSnap = await _firebaseService.GetCollection("Positions")
            .WhereEqualTo("CompanyId", company.Id)
            .GetSnapshotAsync();

        var applicationsSnap = await _firebaseService.GetCollection("Applications")
            .WhereEqualTo("CompanyId", company.Id)
            .GetSnapshotAsync();

        var lista = new List<object>();
        foreach (var doc in positionsSnap.Documents)
        {
            var position = doc.ConvertTo<Position>();

            // contamos las postulaciones de esta plaza
            int cantidad = 0;
            foreach (var appDoc in applicationsSnap.Documents)
            {
                var app = appDoc.ConvertTo<Application>();
                if (app.PositionId == position.Id)
                {
                    cantidad++;
                }
            }

            lista.Add(new
            {
                position = position,
                applicationsCount = cantidad
            });
        }

        return Ok(lista);
    }

    // GET api/positions/{id}
    // ver el detalle de una plaza (cualquier usuario con sesion)
    [Authorize]
    [HttpGet("{id}")]
    public async Task<IActionResult> GetPosition(string id)
    {
        var doc = await _firebaseService.GetCollection("Positions").Document(id).GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La plaza no existe" });
        }

        return Ok(doc.ConvertTo<Position>());
    }

    // PUT api/positions/{id}
    // editar una plaza, solo si no tiene practicantes en curso
    [Authorize(Roles = "empresa")]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdatePosition(string id, PositionDto dto)
    {
        string error = ValidarPlaza(dto);
        if (error != "")
        {
            return BadRequest(new { message = error });
        }

        var docRef = _firebaseService.GetCollection("Positions").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La plaza no existe" });
        }

        var position = doc.ConvertTo<Position>();

        // revisamos que la plaza sea de mi empresa
        var company = await GetMyCompany();
        if (company == null || position.CompanyId != company.Id)
        {
            return StatusCode(403, new { message = "Esta plaza no es de tu empresa" });
        }

        if (position.Status == "cerrada")
        {
            return BadRequest(new { message = "No se puede editar una plaza cerrada" });
        }

        // no se puede editar si hay practicantes en curso
        bool hayPracticantes = await TienePracticantesEnCurso(id);
        if (hayPracticantes)
        {
            return BadRequest(new { message = "No se puede editar la plaza porque tiene practicantes en curso" });
        }

        // calculamos los cupos libres con la nueva cantidad
        int cuposUsados = position.Slots - position.AvailableSlots;
        int nuevosLibres = dto.Slots - cuposUsados;

        if (nuevosLibres < 0)
        {
            return BadRequest(new { message = "La cantidad de cupos no puede ser menor a los cupos ya usados (" + cuposUsados + ")" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Title", dto.Title },
            { "Career", dto.Career },
            { "Slots", dto.Slots },
            { "AvailableSlots", nuevosLibres },
            { "Modality", dto.Modality },
            { "Location", dto.Location },
            { "Schedule", dto.Schedule },
            { "Duration", dto.Duration },
            { "Functions", dto.Functions },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        return Ok(new { message = "Plaza actualizada" });
    }

    // PUT api/positions/{id}/close
    // la empresa cierra su plaza, solo si no tiene practicantes en curso
    [Authorize(Roles = "empresa")]
    [HttpPut("{id}/close")]
    public async Task<IActionResult> ClosePosition(string id)
    {
        var docRef = _firebaseService.GetCollection("Positions").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La plaza no existe" });
        }

        var position = doc.ConvertTo<Position>();

        var company = await GetMyCompany();
        if (company == null || position.CompanyId != company.Id)
        {
            return StatusCode(403, new { message = "Esta plaza no es de tu empresa" });
        }

        if (position.Status == "cerrada")
        {
            return BadRequest(new { message = "La plaza ya esta cerrada" });
        }

        bool hayPracticantes = await TienePracticantesEnCurso(id);
        if (hayPracticantes)
        {
            return BadRequest(new { message = "No se puede cerrar la plaza porque tiene practicantes en curso" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Status", "cerrada" },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        // guardamos el cambio en el historial
        var historyDoc = _firebaseService.GetCollection("History").Document();
        var entry = new HistoryEntry();
        entry.Id = historyDoc.Id;
        entry.Entity = "Position";
        entry.EntityId = id;
        entry.OldStatus = position.Status;
        entry.NewStatus = "cerrada";
        entry.ChangedBy = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        entry.Comment = "Cerrada por la empresa";
        entry.Date = DateTime.UtcNow;
        await historyDoc.SetAsync(entry);

        return Ok(new { message = "Plaza cerrada" });
    }

    // =====================================================
    // ================ FUNCIONES DE AYUDA =================
    // =====================================================

    // revisa que los datos de la plaza esten bien, devuelve "" si todo esta bien
    private string ValidarPlaza(PositionDto dto)
    {
        if (dto.Title == "" || dto.Career == "" || dto.Schedule == "" || dto.Duration == "" || dto.Functions == "")
        {
            return "Puesto, carrera, horario, duracion y funciones son obligatorios";
        }

        if (dto.Slots < 1)
        {
            return "La plaza tiene que tener al menos 1 cupo";
        }

        if (dto.Modality != "presencial" && dto.Modality != "remota" && dto.Modality != "hibrida")
        {
            return "La modalidad tiene que ser presencial, remota o hibrida";
        }

        return "";
    }

    // busca la empresa del usuario que hizo la peticion
    private async Task<Company?> GetMyCompany()
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var userSnap = await _firebaseService.GetCollection("Users").Document(userId).GetSnapshotAsync();
        if (userSnap.Exists == false)
        {
            return null;
        }

        var user = userSnap.ConvertTo<User>();
        if (user.CompanyId == "")
        {
            return null;
        }

        var companySnap = await _firebaseService.GetCollection("Companies").Document(user.CompanyId).GetSnapshotAsync();
        if (companySnap.Exists == false)
        {
            return null;
        }

        return companySnap.ConvertTo<Company>();
    }

    // revisa si la plaza tiene alguna practica "en curso"
    private async Task<bool> TienePracticantesEnCurso(string positionId)
    {
        var snap = await _firebaseService.GetCollection("Internships")
            .WhereEqualTo("PositionId", positionId)
            .GetSnapshotAsync();

        foreach (var doc in snap.Documents)
        {
            var internship = doc.ConvertTo<Internship>();
            if (internship.Status == "en curso")
            {
                return true;
            }
        }

        return false;
    }
}
