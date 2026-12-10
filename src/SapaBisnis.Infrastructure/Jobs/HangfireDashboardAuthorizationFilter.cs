using Hangfire.Dashboard;

namespace SapaBisnis.Infrastructure.Jobs;

/// <summary>
/// Dashboard Hangfire (`/hangfire`) hanya boleh dibuka tim yang sudah
/// login dengan role Admin — antrean job menampilkan isi pesan broadcast
/// dan tidak boleh dilihat sembarang pengguna.
/// </summary>
public class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("Admin");
    }
}
