using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SyncroToHalo.Interfaces;
using SyncroToHalo.Services;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

builder.Services.AddHttpClient();
builder.Services.AddSingleton<ISyncroService, SyncroService>();
builder.Services.AddSingleton<IHaloService, HaloService>();

builder.Build().Run();
