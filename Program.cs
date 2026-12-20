using aspcoreFirstApp.Models;
using aspcoreFirstApp.Services;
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


builder.Services.Configure<MongoDbSettings>(builder.Configuration.GetSection("MongoDb"));
builder.Services.AddSingleton<IMongoClient>(_ =>
{
    var settings = MongoClientSettings.FromConnectionString(
        builder.Configuration["MongoDb:ConnectionString"]);
    settings.ServerSelectionTimeout = TimeSpan.FromSeconds(3); // échoue vite si Mongo est arrêté
    return new MongoClient(settings);
});
builder.Services.AddScoped<ReviewService>();
builder.Services.AddScoped<RentalService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthorization();
app.MapStaticAssets();


app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllers();

app.Run();
