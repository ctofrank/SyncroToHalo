using Microsoft.Azure.Functions.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using SyncroToHalo.Interfaces;
using SyncroToHalo.Services;

[assembly: FunctionsStartup(typeof(SyncroToHalo.Startup))]
namespace SyncroToHalo
{
    public class Startup : FunctionsStartup
    {
        public override void Configure(IFunctionsHostBuilder builder)
        {
            builder.Services.AddHttpClient();
            builder.Services.AddSingleton<ISyncroService, SyncroService>();
            builder.Services.AddSingleton<IHaloService, HaloService>();
            // Register other services as needed
        }
    }
}