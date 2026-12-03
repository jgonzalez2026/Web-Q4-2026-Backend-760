using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.DTOs;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

// controlador del panel de administrador es la coordinacion de practicas
// todo lo de aqui solo lo puede usar el rol (admin)
[ApiController]
[Route("api/admin")]
[Authorize(Roles = "admin")]
public class AdminController : ControllerBase
{
    private readonly FirebaseService _firebaseService;

    public AdminController(FirebaseService firebaseService)
    {
        _firebaseService = firebaseService;
    }
    // ===================== EMPRESAS =====================
    // el get api/admin/companies?status=pendiente
    // lista todas las empresas se puede filtrar por estado
    [HttpGet("companies")]
    public async Task<IActionResult> GetCompanies(string status = "")
    {
        var snapshot = await _firebaseService.GetCollection("Companies").GetSnapshotAsync();

        var lista = new List<Company>();
        foreach (var doc in snapshot.Documents)
        {
            var company = doc.ConvertTo<Company>();

            // si mandaron un estado solo agregamos las que coincidenm
            if (status == "" || company.Status == status)
            {
                lista.Add(company);
            }
        }

        return Ok(lista);
    }

    // put api/admin/companies/{id}/approve
    // aprueba una empresa para que pueda publicar plazas
    [HttpPut("companies/{id}/approve")]
    public async Task<IActionResult> ApproveCompany(string id)
    {
        var docRef = _firebaseService.GetCollection("Companies").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La empresa no existe" });
        }

        var company = doc.ConvertTo<Company>();

        if (company.Status == "aprobada")
        {
            return BadRequest(new { message = "La empresa ya estaba aprobada" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Status", "aprobada" },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory("Company", id, company.Status, "aprobada", "");

        return Ok(new { message = "Empresa aprobada" });
    }

    // put api/admin/companies/{id}/reject
    // rechaza el registro de una empresa
    [HttpPut("companies/{id}/reject")]
    public async Task<IActionResult> RejectCompany(string id)
    {
        var docRef = _firebaseService.GetCollection("Companies").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La empresa no existe" });
        }

        var company = doc.ConvertTo<Company>();

        var cambios = new Dictionary<string, object>
        {
            { "Status", "rechazada" },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory("Company", id, company.Status, "rechazada", "");

        return Ok(new { message = "Empresa rechazada" });
    }

    // put api/admin/companies/{id}
    // editar los datos de una empresa
    [HttpPut("companies/{id}")]
    public async Task<IActionResult> UpdateCompany(string id, UpdateCompanyDto dto)
    {
        if (dto.Name == "")
        {
            return BadRequest(new { message = "El nombre de la empresa es obligatorio" });
        }

        var docRef = _firebaseService.GetCollection("Companies").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La empresa no existe" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Name", dto.Name },
            { "Email", dto.Email },
            { "Phone", dto.Phone },
            { "Address", dto.Address },
            { "ContactName", dto.ContactName },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        return Ok(new { message = "Empresa actualizada" });
    }

    // PUT api/admin/companies/{id}/deactivate
    // desactiva la empresa y su usuario 
    [HttpPut("companies/{id}/deactivate")]
    public async Task<IActionResult> DeactivateCompany(string id)
    {
        var docRef = _firebaseService.GetCollection("Companies").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La empresa no existe" });
        }

        var company = doc.ConvertTo<Company>();

        var cambios = new Dictionary<string, object>
        {
            { "IsActive", false },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        // tambien desactivamos al usuario de la empresa para que no pueda entrar
        if (company.UserId != "")
        {
            var cambiosUsuario = new Dictionary<string, object>
            {
                { "IsActive", false },
                { "UpdatedAt", DateTime.UtcNow }
            };
            await _firebaseService.GetCollection("Users").Document(company.UserId).UpdateAsync(cambiosUsuario);
        }

        await SaveHistory("Company", id, "activa", "desactivada", "");

        return Ok(new { message = "Empresa desactivada" });
    }

    // put api/admin/companies/{id}/activate
    // vuelve a activar una empresa desactivada
    [HttpPut("companies/{id}/activate")]
    public async Task<IActionResult> ActivateCompany(string id)
    {
        var docRef = _firebaseService.GetCollection("Companies").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La empresa no existe" });
        }

        var company = doc.ConvertTo<Company>();

        var cambios = new Dictionary<string, object>
        {
            { "IsActive", true },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        if (company.UserId != "")
        {
            var cambiosUsuario = new Dictionary<string, object>
            {
                { "IsActive", true },
                { "UpdatedAt", DateTime.UtcNow }
            };
            await _firebaseService.GetCollection("Users").Document(company.UserId).UpdateAsync(cambiosUsuario);
        }

        await SaveHistory("Company", id, "desactivada", "activa", "");

        return Ok(new { message = "Empresa activada" });
    }


    // ==================== ESTUDIANTES ====================
    // get api/admin/students?career=Ingenieria en Sistemas
    // lista los estudiantes -sin la contraseña
    [HttpGet("students")]
    public async Task<IActionResult> GetStudents(string career = "")
    {
        var snapshot = await _firebaseService.GetCollection("Users")
            .WhereEqualTo("Role", "estudiante")
            .GetSnapshotAsync();

        var lista = new List<object>();
        foreach (var doc in snapshot.Documents)
        {
            var user = doc.ConvertTo<User>();

            if (career != "" && user.Career != career)
            {
                continue; // es por si no es de la carrera que buscamos
            }

            lista.Add(new
            {
                id = user.Id,
                fullName = user.FullName,
                email = user.Email,
                career = user.Career,
                accountNumber = user.AccountNumber,
                isEnabledForInternship = user.IsEnabledForInternship,
                isActive = user.IsActive,
                createdAt = user.CreatedAt
            });
        }

        return Ok(lista);
    }

    // put api/admin/students/{id}/enable
    // habilita al estudiante para hacer la practica
    [HttpPut("students/{id}/enable")]
    public async Task<IActionResult> EnableStudent(string id, EnableStudentDto dto)
    {
        if (dto.Career == "" || dto.AccountNumber == "")
        {
            return BadRequest(new { message = "La carrera y el numero de cuenta son obligatorios" });
        }

        var docRef = _firebaseService.GetCollection("Users").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "El estudiante no existe" });
        }

        var user = doc.ConvertTo<User>();

        if (user.Role != "estudiante")
        {
            return BadRequest(new { message = "Este usuario no es estudiante" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "IsEnabledForInternship", true },
            { "Career", dto.Career },
            { "AccountNumber", dto.AccountNumber },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory("User", id, "no habilitado", "habilitado", "");

        return Ok(new { message = "Estudiante habilitado para la practica" });
    }

    // PUT api/admin/students/{id}/disable-internship
    // le quita la habilitacion al estudiante
    [HttpPut("students/{id}/disable-internship")]
    public async Task<IActionResult> DisableStudentInternship(string id)
    {
        var docRef = _firebaseService.GetCollection("Users").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "El estudiante no existe" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "IsEnabledForInternship", false },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory("User", id, "habilitado", "no habilitado", "");

        return Ok(new { message = "Se quito la habilitacion del estudiante" });
    }

    // put api/admin/students/{id}
    // editar datos del estudiante
    [HttpPut("students/{id}")]
    public async Task<IActionResult> UpdateStudent(string id, UpdateStudentDto dto)
    {
        if (dto.FullName == "")
        {
            return BadRequest(new { message = "El nombre es obligatorio" });
        }

        var docRef = _firebaseService.GetCollection("Users").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "El estudiante no existe" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "FullName", dto.FullName },
            { "Career", dto.Career },
            { "AccountNumber", dto.AccountNumber },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        return Ok(new { message = "Estudiante actualizado" });
    }

    // put api/admin/students/{id}/deactivate
    // desactiva la cuenta del estudiante (no se borra)
    [HttpPut("students/{id}/deactivate")]
    public async Task<IActionResult> DeactivateStudent(string id)
    {
        var docRef = _firebaseService.GetCollection("Users").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "El estudiante no existe" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "IsActive", false },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory("User", id, "activo", "desactivado", "");

        return Ok(new { message = "Estudiante desactivado" });
    }

    // PUT api/admin/students/{id}/activate
    [HttpPut("students/{id}/activate")]
    public async Task<IActionResult> ActivateStudent(string id)
    {
        var docRef = _firebaseService.GetCollection("Users").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "El estudiante no existe" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "IsActive", true },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory("User", id, "desactivado", "activo", "");

        return Ok(new { message = "Estudiante activado" });
    }


    // ===================== CARRERAS ======================
    // get api/admin/careers
    // lista de carreras con sus horas
    [AllowAnonymous]
    [HttpGet("careers")]
    public async Task<IActionResult> GetCareers()
    {
        var snapshot = await _firebaseService.GetCollection("Careers").GetSnapshotAsync();

        var lista = new List<Career>();
        foreach (var doc in snapshot.Documents)
        {
            lista.Add(doc.ConvertTo<Career>());
        }

        return Ok(lista);
    }

    // post api/admin/careers
    // crea una carrera con las horas que pide
    [HttpPost("careers")]
    public async Task<IActionResult> CreateCareer(CareerDto dto)
    {
        if (dto.Name == "")
        {
            return BadRequest(new { message = "El nombre de la carrera es obligatorio" });
        }

        if (dto.RequiredHours <= 0)
        {
            return BadRequest(new { message = "Las horas tienen que ser mayores a 0" });
        }

        var careersCollection = _firebaseService.GetCollection("Careers");

        // revisamos que no exista ya una carrera con ese nombre
        var existe = await careersCollection.WhereEqualTo("Name", dto.Name).GetSnapshotAsync();
        if (existe.Count > 0)
        {
            return BadRequest(new { message = "Esa carrera ya existe, mejor editala" });
        }

        var newDoc = careersCollection.Document();

        var career = new Career();
        career.Id = newDoc.Id;
        career.Name = dto.Name;
        career.RequiredHours = dto.RequiredHours;

        await newDoc.SetAsync(career);

        return Ok(new { message = "Carrera creada", id = career.Id });
    }

    // put api/admin/careers/{id}
    // cambia el nombre o las horas de una carrera
    [HttpPut("careers/{id}")]
    public async Task<IActionResult> UpdateCareer(string id, CareerDto dto)
    {
        if (dto.Name == "" || dto.RequiredHours <= 0)
        {
            return BadRequest(new { message = "Nombre y horas (mayor a 0) son obligatorios" });
        }

        var docRef = _firebaseService.GetCollection("Careers").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La carrera no existe" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Name", dto.Name },
            { "RequiredHours", dto.RequiredHours }
        };
        await docRef.UpdateAsync(cambios);

        return Ok(new { message = "Carrera actualizada" });
    }

    
    // ====================== PLAZAS =======================
    // get api/admin/positions?status=pendiente
    // lista las plazas con el nombre de la empresa y cuantas postulaciones tienen
    [HttpGet("positions")]
    public async Task<IActionResult> GetPositions(string status = "")
    {
        var positionsSnapshot = await _firebaseService.GetCollection("Positions").GetSnapshotAsync();
        var companiesSnapshot = await _firebaseService.GetCollection("Companies").GetSnapshotAsync();
        var applicationsSnapshot = await _firebaseService.GetCollection("Applications").GetSnapshotAsync();

        // guardamos los nombres de las empresas en un diccionario para buscarlos facil
        var nombresEmpresas = new Dictionary<string, string>();
        foreach (var doc in companiesSnapshot.Documents)
        {
            var company = doc.ConvertTo<Company>();
            nombresEmpresas[company.Id] = company.Name;
        }

        var lista = new List<object>();
        foreach (var doc in positionsSnapshot.Documents)
        {
            var position = doc.ConvertTo<Position>();

            if (status != "" && position.Status != status)
            {
                continue;
            }

            // contamos las postulaciones de esta plaza
            int cantidadPostulaciones = 0;
            foreach (var appDoc in applicationsSnapshot.Documents)
            {
                var app = appDoc.ConvertTo<Application>();
                if (app.PositionId == position.Id)
                {
                    cantidadPostulaciones++;
                }
            }

            string nombreEmpresa = "";
            if (nombresEmpresas.ContainsKey(position.CompanyId))
            {
                nombreEmpresa = nombresEmpresas[position.CompanyId];
            }

            lista.Add(new
            {
                position = position,
                companyName = nombreEmpresa,
                applicationsCount = cantidadPostulaciones
            });
        }

        return Ok(lista);
    }

    // get api/admin/positions/summary
    // separa las plazas en abiertas, ocupadas y sin postulantes
    [HttpGet("positions/summary")]
    public async Task<IActionResult> GetPositionsSummary()
    {
        var positionsSnapshot = await _firebaseService.GetCollection("Positions").GetSnapshotAsync();
        var applicationsSnapshot = await _firebaseService.GetCollection("Applications").GetSnapshotAsync();

        var abiertas = new List<Position>();
        var ocupadas = new List<Position>();
        var sinPostulantes = new List<Position>();

        foreach (var doc in positionsSnapshot.Documents)
        {
            var position = doc.ConvertTo<Position>();

            // ocupada = ya no le quedan cupos
            if (position.AvailableSlots == 0)
            {
                ocupadas.Add(position);
                continue;
            }

            // abierta = publicada y con cupos
            if (position.Status == "publicada")
            {
                abiertas.Add(position);

                // revisamos si alguien ya postulo
                bool tienePostulantes = false;
                foreach (var appDoc in applicationsSnapshot.Documents)
                {
                    var app = appDoc.ConvertTo<Application>();
                    if (app.PositionId == position.Id)
                    {
                        tienePostulantes = true;
                        break;
                    }
                }

                if (tienePostulantes == false)
                {
                    sinPostulantes.Add(position);
                }
            }
        }

        return Ok(new
        {
            abiertas = abiertas,
            ocupadas = ocupadas,
            sinPostulantes = sinPostulantes
        });
    }

    // PUT api/admin/positions/{id}/publish
    // publica una plaza para que los estudiantes la vean
    [HttpPut("positions/{id}/publish")]
    public async Task<IActionResult> PublishPosition(string id)
    {
        var docRef = _firebaseService.GetCollection("Positions").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La plaza no existe" });
        }

        var position = doc.ConvertTo<Position>();

        if (position.Status == "publicada")
        {
            return BadRequest(new { message = "La plaza ya esta publicada" });
        }

        if (position.Status == "cerrada")
        {
            return BadRequest(new { message = "No se puede publicar una plaza cerrada" });
        }

        // revisamos que la empresa este aprobada y activa
        var companyDoc = await _firebaseService.GetCollection("Companies").Document(position.CompanyId)
            .GetSnapshotAsync();
        if (companyDoc.Exists == false)
        {
            return BadRequest(new { message = "La empresa de esta plaza no existe" });
        }

        var company = companyDoc.ConvertTo<Company>();
        if (company.Status != "aprobada" || company.IsActive == false)
        {
            return BadRequest(new { message = "La empresa no esta aprobada o esta desactivada" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Status", "publicada" },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory("Position", id, position.Status, "publicada", "");

        return Ok(new { message = "Plaza publicada" });
    }

    // put api/admin/positions/{id}/close
    // cierra una plaza
    [HttpPut("positions/{id}/close")]
    public async Task<IActionResult> ClosePosition(string id)
    {
        var docRef = _firebaseService.GetCollection("Positions").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La plaza no existe" });
        }

        var position = doc.ConvertTo<Position>();

        var cambios = new Dictionary<string, object>
        {
            { "Status", "cerrada" },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory("Position", id, position.Status, "cerrada", "Cerrada por la coordinacion");

        return Ok(new { message = "Plaza cerrada" });
    }

    // put api/admin/positions/{id}/suspend
    // suspende una plaza (deja de verse pero se puede volver a publicar)
    [HttpPut("positions/{id}/suspend")]
    public async Task<IActionResult> SuspendPosition(string id)
    {
        var docRef = _firebaseService.GetCollection("Positions").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La plaza no existe" });
        }

        var position = doc.ConvertTo<Position>();

        if (position.Status == "cerrada")
        {
            return BadRequest(new { message = "La plaza ya esta cerrada" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Status", "suspendida" },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory("Position", id, position.Status, "suspendida", "Suspendida por la coordinacion");

        return Ok(new { message = "Plaza suspendida" });
    }


    // ================ FUNCIONES DE AYUDA =================

// guarda un registro en la coleccion History
    private async Task SaveHistory(string entity, string entityId, string oldStatus, string newStatus, string comment)
    {
        var newDoc = _firebaseService.GetCollection("History").Document();

        var entry = new HistoryEntry();
        entry.Id = newDoc.Id;
        entry.Entity = entity;
        entry.EntityId = entityId;
        entry.OldStatus = oldStatus;
        entry.NewStatus = newStatus;
        entry.ChangedBy = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        entry.Comment = comment;
        entry.Date = DateTime.UtcNow;

        await newDoc.SetAsync(entry);
    }
}
