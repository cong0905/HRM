using HRM.GUI.Integration;

using HRM.BLL.Interfaces;
using HRM.BLL.Services;
using HRM.DAL.Context;
using HRM.DAL.Repositories;
using HRM.Common.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;


namespace HRM.GUI;

static class Program
{
    public static IServiceProvider ServiceProvider { get; private set; } = null!;

    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        ConfigureServices(services, configuration);
        ServiceProvider = services.BuildServiceProvider();

        Application.Run(ServiceProvider.GetRequiredService<Forms.Auth.frmLogin>());
    }

    private static void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        const string fallbackConnection =
            @"Server=(localdb)\MSSQLLocalDB;Database=HRM_System;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";
        var connectionString = configuration.GetConnectionString("DefaultConnection") ?? fallbackConnection;

        services.AddDbContext<HrmDbContext>(options =>
            options.UseSqlServer(connectionString)
                   .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

        // Repositories
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<INhanVienRepository, NhanVienRepository>();
        services.AddScoped<IPhongBanRepository, PhongBanRepository>();
        services.AddScoped<IChamCongRepository, ChamCongRepository>();
        services.AddScoped<IDonNghiPhepRepository, DonNghiPhepRepository>();
        services.AddScoped<ISoNgayPhepRepository, SoNgayPhepRepository>();
        services.AddScoped<ITaiKhoanRepository, TaiKhoanRepository>();
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
        services.AddScoped<IPhongVanRepository, PhongVanRepository>();
        services.AddScoped<ITinTuyenDungRepository, TinTuyenDungRepository>();
        services.AddScoped<IBangLuongRepository, BangLuongRepository>();
        services.AddScoped<IUngVienRepository, UngVienRepository>();

        // Services (BLL)
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<NhanVienService>();
        services.AddScoped<INhanVienService>(provider =>
        {
            var session = provider.GetRequiredService<HrmApiSession>();
            var legacy = provider.GetRequiredService<NhanVienService>();
            return session.Enabled ? new ApiEmployeeService(session, legacy) : legacy;
        });
        services.AddSingleton(_ => new HrmApiSession(configuration["HrmApi:Origin"], configuration["HrmApi:PinnedCertificatePath"]));
        services.AddScoped<PhongBanService>();
        services.AddScoped<IPhongBanService>(provider =>
        {
            var session = provider.GetRequiredService<HrmApiSession>();
            var legacy = provider.GetRequiredService<PhongBanService>();
            return session.Enabled ? new ApiDepartmentService(session, legacy) : legacy;
        });
        services.AddScoped<ChamCongService>();
        services.AddScoped<IChamCongService>(provider =>
        {
            var api = provider.GetRequiredService<HrmApiSession>();
            var legacy = provider.GetRequiredService<ChamCongService>();
            return api.Enabled
                ? new ApiAttendanceService(api, legacy, provider.GetRequiredService<NhanVienService>())
                : legacy;
        });
        services.AddScoped<DonNghiPhepService>();
        services.AddScoped<IDonNghiPhepService>(provider =>
        {
            var api = provider.GetRequiredService<HrmApiSession>();
            return api.Enabled ? new ApiLeaveService(api) : provider.GetRequiredService<DonNghiPhepService>();
        });
        services.AddScoped<ITaiKhoanService, TaiKhoanService>();
        services.AddScoped<HieuSuatService>();
        services.AddScoped<IHieuSuatService>(provider =>
        {
            var api = provider.GetRequiredService<HrmApiSession>();
            return api.Enabled ? new ApiPerformanceService(api, provider.GetRequiredService<INhanVienService>())
                : provider.GetRequiredService<HieuSuatService>();
        });
        services.AddScoped<IPhongVanService, PhongVanService>();
        services.AddScoped<ITinTuyenDungService, TinTuyenDungService>();
        services.AddScoped<IBangLuongService, BangLuongService>();
        services.AddScoped<IUngVienService, UngVienService>();
        services.AddScoped<GeminiService>();
        services.AddScoped<IGeminiService>(provider =>
        {
            var api = provider.GetRequiredService<HrmApiSession>();
            return api.Enabled ? new ApiAssistantService(api) : provider.GetRequiredService<GeminiService>();
        });
        services.AddScoped<IDashboardService, DashboardService>();

        // Email sender - configure from appsettings.json (Smtp section)
        var smtpHost = configuration.GetValue<string>("Smtp:Host");
        if (!string.IsNullOrEmpty(smtpHost))
        {
            var smtpPort = configuration.GetValue<int>("Smtp:Port");
            var smtpUser = configuration.GetValue<string>("Smtp:User");
            var smtpPass = configuration.GetValue<string>("Smtp:Pass");
            var enableSsl = configuration.GetValue<bool>("Smtp:EnableSsl");
            services.AddSingleton<IEmailSender>(new SmtpEmailSender(smtpHost, smtpPort, smtpUser, smtpPass, enableSsl));
        }
        else
        {
            // Register a no-op sender when SMTP not configured (development)
            services.AddSingleton<IEmailSender, HRM.Common.Helpers.NullEmailSender>();
        }

        // Forms
        services.AddTransient<Forms.Auth.frmLogin>();
        services.AddTransient<Forms.Auth.frmQuenMatKhau>();
        services.AddTransient<Forms.Auth.frmDatLaiMatKhau>();
        services.AddTransient<Forms.Main.frmMain>();
        services.AddTransient<Forms.Auth.frmTaoTaiKhoan>();
        services.AddTransient<Forms.Main.frmThemNhanVien>();
        services.AddTransient<Forms.Main.frmThemPhongVan>();
        services.AddTransient<Forms.Main.PhongVan.frmSuaPhongVan>();
        services.AddTransient<Forms.Main.TinTuyenDung.frmThemTinTuyenDung>();
        services.AddTransient<Forms.Main.TinTuyenDung.frmSuaTinTuyenDung>();
        services.AddTransient<Forms.Main.UngVien.frmThemUngVien>();
        services.AddTransient<Forms.Main.UngVien.frmSuaUngVien>();
        services.AddTransient<Forms.Main.frmPhongBan>();
        services.AddTransient<Forms.Chat.frmChatBot>();
    }
}
