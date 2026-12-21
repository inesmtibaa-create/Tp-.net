using aspcoreFirstApp.Data;
using aspcoreFirstApp.Models;
using aspcoreFirstApp.Repositories;
using aspcoreFirstApp.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microting.EntityFrameworkCore.MySql.Infrastructure;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();


var catalogCs = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(catalogCs, Microsoft.EntityFrameworkCore.ServerVersion.AutoDetect(catalogCs)));


var rentalCs = builder.Configuration.GetConnectionString("DefaultConnection2");
builder.Services.AddDbContext<RentalDbContext>(options =>
    options.UseMySql(rentalCs, Microsoft.EntityFrameworkCore.ServerVersion.AutoDetect(rentalCs),
        // MySQL ne connaît pas les schémas : on ignore HasDefaultSchema("rental")
        mySql => mySql.SchemaBehavior(MySqlSchemaBehavior.Ignore)));


// ===== TP4 II.1 - Identity (Q6 : troisième contexte, base CinemaIdentityDb) =====
var identityCs = builder.Configuration.GetConnectionString("IdentityConnection");
builder.Services.AddDbContext<AppIdentityDbContext>(options =>
    options.UseMySql(identityCs, Microsoft.EntityFrameworkCore.ServerVersion.AutoDetect(identityCs)));

builder.Services.AddDefaultIdentity<ApplicationUser>(o => o.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppIdentityDbContext>();
builder.Services.AddRazorPages();   // les pages Identity (Register, Login...) sont des Razor Pages

// II.1.6 - Politique de mot de passe
builder.Services.Configure<IdentityOptions>(o =>
{
    o.Password.RequiredLength = 8;
    o.Password.RequireDigit = true;
    o.Password.RequireUppercase = true;
    o.Password.RequireLowercase = true;
    o.Password.RequireNonAlphanumeric = false;
    o.User.RequireUniqueEmail = true;
});

builder.Services.Configure<MongoDbSettings>(builder.Configuration.GetSection("MongoDb"));
builder.Services.AddSingleton<IMongoClient>(_ =>
{
    var settings = MongoClientSettings.FromConnectionString(
        builder.Configuration["MongoDb:ConnectionString"]);
    settings.ServerSelectionTimeout = TimeSpan.FromSeconds(3); // échoue vite si Mongo est arrêté
    return new MongoClient(settings);
});
// TP4 I.2 - Repository générique.
// La ligne du sujet ci-dessous provoque l'erreur de Q1 (DbContext non résolu) :
// builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
// Solution : on associe chaque entité au contexte qui la possède.
// Catalogue (CinemaDb)
builder.Services.AddScoped<IGenericRepository<Movie>, GenericRepository<ApplicationDbContext, Movie>>();
builder.Services.AddScoped<IGenericRepository<Genre>, GenericRepository<ApplicationDbContext, Genre>>();
// Location (CinemaRentalDb)
builder.Services.AddScoped<IGenericRepository<Customer>, GenericRepository<RentalDbContext, Customer>>();
builder.Services.AddScoped<IGenericRepository<Rental>, GenericRepository<RentalDbContext, Rental>>();
builder.Services.AddScoped<IGenericRepository<MembershipType>, GenericRepository<RentalDbContext, MembershipType>>();

// TP4 I.3 - Repositories spécifiques
builder.Services.AddScoped<IMovieRepository, MovieRepository>();
builder.Services.AddScoped<IReviewRepository, ReviewRepository>();   // MongoDB

// TP4 I.4 - Services
builder.Services.AddScoped<IMovieService, MovieService>();

// TP4 Q5 - expérience "captive dependency" (à tester puis remettre en commentaire) :
// 1) Remplacer AddScoped par AddSingleton -> erreur au démarrage en Development :
// builder.Services.AddSingleton<IMovieService, MovieService>();
// 2) Désactiver la validation pour observer le comportement "en production" :
// builder.Host.UseDefaultServiceProvider(o => { o.ValidateScopes = false; o.ValidateOnBuild = false; });

builder.Services.AddScoped<ReviewService>();
builder.Services.AddScoped<IRentalService, RentalService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();   // TP4 II.2 / Q8

var app = builder.Build();

// TP4 II.3 - Seed des rôles et du compte administrateur (idempotent)
using (var scope = app.Services.CreateScope())
{
    await IdentitySeeder.SeedAsync(scope.ServiceProvider);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
// Q7 : UseAuthentication (qui est l'utilisateur ?) AVANT UseAuthorization (a-t-il le droit ?)
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();


app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllers();
app.MapRazorPages();   // pages Identity (/Identity/Account/...)

app.Run();
