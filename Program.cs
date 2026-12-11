using System.Text;
using AnnualR.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Controllers and Swagger (with an Authorize button for the login token)
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste only the token from the login response."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// CORS: lets the HTML/JavaScript frontend call this API from the browser.
// Development setting. Before the final demo, restrict it to the frontend address.
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

// Repositories (fake now, real database later)
builder.Services.AddSingleton<IUserRepository, FakeUserRepository>();
builder.Services.AddSingleton<IDepartmentRepository, FakeDepartmentRepository>();
builder.Services.AddSingleton<ISemesterRepository, FakeSemesterRepository>();
builder.Services.AddSingleton<ICourseRepository, FakeCourseRepository>();
builder.Services.AddSingleton<ICloRepository, FakeCloRepository>();
builder.Services.AddSingleton<IPloRepository, FakePloRepository>();
builder.Services.AddSingleton<IEvaluationRepository, FakeEvaluationRepository>();
builder.Services.AddSingleton<IRemedialPlanRepository, FakeRemedialPlanRepository>();
builder.Services.AddSingleton<IPloEditRepository, FakePloEditRepository>(); builder.Services.AddSingleton<IInstructorRepository, FakeInstructorRepository>();
builder.Services.AddSingleton<ICoordinatorRepository, FakeCoordinatorRepository>();
builder.Services.AddSingleton<IInstructorRepository, FakeInstructorRepository>();
// JWT login
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!)),
            NameClaimType = "name",
            RoleClaimType = "role"
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("Frontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
