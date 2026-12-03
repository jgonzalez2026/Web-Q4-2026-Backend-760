using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using PW_Q4_2026_Backend_760.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---------- SERVICIOS ----------

// agregamos los controladores
builder.Services.AddControllers();

// para la documentacion de la API (se ve en /scalar)
builder.Services.AddOpenApi();

// el servicio de firebase, solo se crea una vez para toda la app
builder.Services.AddSingleton<FirebaseService>();

// ---------- JWT ----------
// leemos la configuracion del token desde appsettings.json
string jwtKey = builder.Configuration["Jwt:Key"]!;
string jwtIssuer = builder.Configuration["Jwt:Issuer"]!;
string jwtAudience = builder.Configuration["Jwt:Audience"]!;

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true, // revisa que el token no este vencido
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

// ---------- CORS ----------
// para que el frontend de angular (puerto 4200) pueda llamar a la API
builder.Services.AddCors(options =>
{
    options.AddPolicy("PermitirAngular", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

// ---------- MANEJO DE ERRORES ----------
// si algo truena en cualquier endpoint devolvemos un mensaje en vez de que se caiga
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        Console.WriteLine("ERROR: " + ex.Message);
        context.Response.StatusCode = 500;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { message = "Ocurrio un error en el servidor", detalle = ex.Message });
    }
});

// ---------- PIPELINE ----------
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // abrir https://localhost:PUERTO/scalar para probar
}

app.UseHttpsRedirection();

app.UseCors("PermitirAngular");

// primero autenticacion y despues autorizacion (el orden importa)
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
