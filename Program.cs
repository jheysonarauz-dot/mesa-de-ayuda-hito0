using MesaAyuda.Components;
using MesaAyuda.Data;
using MesaAyuda.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddScoped<ITicketRepositorio, TicketRepositorioMySql>();
builder.Services.AddScoped<TicketServicio>();

builder.Services.AddScoped<ICategoriaRepositorio, CategoriaRepositorioMySql>();
builder.Services.AddScoped<CategoriaServicio>();

builder.Services.AddScoped<ITecnicoRepositorio, TecnicoRepositorioMySql>();
builder.Services.AddScoped<TecnicoServicio>();

builder.Services.AddScoped<IReporteRepositorio, ReporteRepositorioMySql>();
builder.Services.AddScoped<ReporteServicio>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();