using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Infrastructure.Persistence.Seed;

public static class SeedData
{
    public static readonly string[] PermissionKeys =
    [
        "users.read",
        "users.manage",
        "products.read",
        "products.create",
        "products.update",
        "products.delete",
        // Inbox Tim (Tahap 2): baca, balas, assign, dan kelola status/label/catatan.
        "inbox.read",
        "inbox.reply",
        "inbox.assign",
        "inbox.manage",
        // Kontak & Pipeline (Tahap 3): baca dan kelola kontak, baca dan
        // kelola tahap pipeline + kartu deal.
        "contacts.read",
        "contacts.manage",
        "pipeline.read",
        "pipeline.manage",
        // Katalog, Order & Booking (Tahap 4): baca dan kelola katalog,
        // order, dan slot booking.
        "catalog.read",
        "catalog.manage",
        "orders.read",
        "orders.manage",
        "bookings.read",
        "bookings.manage",
        // Pembayaran QRIS (Tahap 5): baca dan buat pembayaran Midtrans.
        "payments.read",
        "payments.manage",
        // Template, broadcast, FAQ & AI agent (Tahap 6).
        "templates.read",
        "templates.manage",
        "broadcasts.read",
        "broadcasts.manage",
        "faq.read",
        "faq.manage",
        "ai.manage",
        // Dashboard ringkasan (Tahap 7).
        "dashboard.read"
    ];

    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // IsInMemory() hanya ada di paket Microsoft.EntityFrameworkCore.InMemory;
        // cek nama provider agar Infrastructure tidak perlu mereferensikannya.
        if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory")
        {
            await db.Database.EnsureCreatedAsync();
        }
        else if (!db.Database.GetMigrations().Any())
        {
            // Belum ada migrasi sama sekali — template baru di-clone dan
            // `dotnet ef migrations add InitialCreate` belum dijalankan.
            // Buat skema langsung agar run pertama tetap jalan.
            // Catatan: database yang dibuat dengan cara ini harus dihapus
            // dulu sebelum migrasi pertama ditambahkan (lihat README).
            var logger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("SeedData");
            logger?.LogWarning(
                "Tidak ada migrasi EF Core. Membuat skema dengan EnsureCreatedAsync. " +
                "Jalankan 'dotnet ef migrations add InitialCreate' sebelum run pertama di proyek baru.");
            await EnsureSchemaAsync(db);
        }
        else
        {
            try
            {
                await db.Database.MigrateAsync();
            }
            catch (InvalidOperationException ex)
            {
                // Hanya kesalahan migrasi yang ditangkap; kesalahan koneksi
                // atau SQL lain tetap dilempar supaya tidak tersembunyi.
                var logger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("SeedData");
                logger?.LogWarning(ex,
                    "MigrateAsync gagal, lanjut dengan EnsureCreatedAsync sebagai fallback.");
                await EnsureSchemaAsync(db);
            }
        }

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        foreach (var (name, description) in new[] { ("Admin", "Administrator sistem"), ("User", "Pengguna biasa") })
        {
            if (!await roleManager.RoleExistsAsync(name))
            {
                await roleManager.CreateAsync(new AppRole { Name = name, Description = description });
            }
        }

        foreach (var key in PermissionKeys)
        {
            if (!await db.Permissions.AnyAsync(p => p.Key == key))
            {
                db.Permissions.Add(new Permission { Key = key, Description = $"Izin {key}" });
            }
        }
        await db.SaveChangesAsync();

        var allPermissions = await db.Permissions.ToListAsync();
        var adminRole = await roleManager.FindByNameAsync("Admin");
        if (adminRole is not null)
        {
            foreach (var permission in allPermissions)
            {
                if (!await db.RolePermissions.AnyAsync(rp => rp.RoleId == adminRole.Id && rp.PermissionId == permission.Id))
                {
                    db.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = permission.Id });
                }
            }
            await db.SaveChangesAsync();
        }

        // Role User hanya boleh membaca produk — tidak bisa buat, ubah, atau hapus.
        var userRole = await roleManager.FindByNameAsync("User");
        var readProducts = allPermissions.FirstOrDefault(p => p.Key == "products.read");
        if (userRole is not null && readProducts is not null
            && !await db.RolePermissions.AnyAsync(rp => rp.RoleId == userRole.Id && rp.PermissionId == readProducts.Id))
        {
            db.RolePermissions.Add(new RolePermission { RoleId = userRole.Id, PermissionId = readProducts.Id });
            await db.SaveChangesAsync();
        }

        // Role User adalah peran Agent di inbox (Tahap 2): boleh membaca,
        // membalas, assign, dan mengelola status/label/catatan percakapan.
        // Tanpa izin ini, akun agent kedua tidak bisa bergantian menangani
        // satu percakapan (bukti selesai Tahap 2).
        if (userRole is not null)
        {
            var inboxKeys = new[] { "inbox.read", "inbox.reply", "inbox.assign", "inbox.manage" };
            var inboxPermissions = allPermissions.Where(p => inboxKeys.Contains(p.Key)).ToList();
            foreach (var permission in inboxPermissions)
            {
                if (!await db.RolePermissions.AnyAsync(rp => rp.RoleId == userRole.Id && rp.PermissionId == permission.Id))
                {
                    db.RolePermissions.Add(new RolePermission { RoleId = userRole.Id, PermissionId = permission.Id });
                }
            }
            await db.SaveChangesAsync();
        }

        // Role User adalah peran Agent di kontak & pipeline (Tahap 3):
        // boleh membaca dan mengelola kontak, tahap, dan kartu deal —
        // agent yang follow-up pelanggan harus bisa memindahkan kartu
        // kanban, bukan hanya melihatnya.
        if (userRole is not null)
        {
            var pipelineKeys = new[] { "contacts.read", "contacts.manage", "pipeline.read", "pipeline.manage" };
            var pipelinePermissions = allPermissions.Where(p => pipelineKeys.Contains(p.Key)).ToList();
            foreach (var permission in pipelinePermissions)
            {
                if (!await db.RolePermissions.AnyAsync(rp => rp.RoleId == userRole.Id && rp.PermissionId == permission.Id))
                {
                    db.RolePermissions.Add(new RolePermission { RoleId = userRole.Id, PermissionId = permission.Id });
                }
            }
            await db.SaveChangesAsync();
        }

        // Role User adalah peran Agent di katalog, order & booking
        // (Tahap 4): boleh membaca dan mengelola katalog, membuat order
        // dari chat, dan membuat/membatalkan slot booking.
        if (userRole is not null)
        {
            var catalogKeys = new[] { "catalog.read", "catalog.manage", "orders.read", "orders.manage", "bookings.read", "bookings.manage" };
            var catalogPermissions = allPermissions.Where(p => catalogKeys.Contains(p.Key)).ToList();
            foreach (var permission in catalogPermissions)
            {
                if (!await db.RolePermissions.AnyAsync(rp => rp.RoleId == userRole.Id && rp.PermissionId == permission.Id))
                {
                    db.RolePermissions.Add(new RolePermission { RoleId = userRole.Id, PermissionId = permission.Id });
                }
            }
            await db.SaveChangesAsync();
        }

        // Role User adalah peran Agent di pembayaran QRIS (Tahap 5):
        // boleh membuat pembayaran untuk order dan melihat statusnya.
        if (userRole is not null)
        {
            var paymentKeys = new[] { "payments.read", "payments.manage" };
            var paymentPermissions = allPermissions.Where(p => paymentKeys.Contains(p.Key)).ToList();
            foreach (var permission in paymentPermissions)
            {
                if (!await db.RolePermissions.AnyAsync(rp => rp.RoleId == userRole.Id && rp.PermissionId == permission.Id))
                {
                    db.RolePermissions.Add(new RolePermission { RoleId = userRole.Id, PermissionId = permission.Id });
                }
            }
            await db.SaveChangesAsync();
        }

        // Role User adalah peran Agent di template, broadcast & FAQ (Tahap 6):
        // boleh membaca template/FAQ dan melihat broadcast, serta menyalakan/
        // mematikan AI per percakapan (ai.manage). Membuat template, FAQ, dan
        // broadcast hanya untuk Admin — broadcast adalah keputusan bisnis.
        if (userRole is not null)
        {
            var tahap6Keys = new[] { "templates.read", "broadcasts.read", "faq.read", "ai.manage" };
            var tahap6Permissions = allPermissions.Where(p => tahap6Keys.Contains(p.Key)).ToList();
            foreach (var permission in tahap6Permissions)
            {
                if (!await db.RolePermissions.AnyAsync(rp => rp.RoleId == userRole.Id && rp.PermissionId == permission.Id))
                {
                    db.RolePermissions.Add(new RolePermission { RoleId = userRole.Id, PermissionId = permission.Id });
                }
            }
            await db.SaveChangesAsync();

            // Dashboard (Tahap 7): Agent boleh membaca ringkasan — isinya
            // angka harian + percakapan/order terbaru, bukan data sensitif.
            var dashboardPermission = allPermissions.FirstOrDefault(p => p.Key == "dashboard.read");
            if (dashboardPermission is not null
                && !await db.RolePermissions.AnyAsync(rp => rp.RoleId == userRole.Id && rp.PermissionId == dashboardPermission.Id))
            {
                db.RolePermissions.Add(new RolePermission { RoleId = userRole.Id, PermissionId = dashboardPermission.Id });
                await db.SaveChangesAsync();
            }
        }

        // Password admin HANYA dari environment SEED_ADMIN_PASSWORD
        // atau konfigurasi Seed:AdminPassword (appsettings.Development.json).
        // Tidak ada lagi fallback diam-diam ke password default.
        var adminPassword = Environment.GetEnvironmentVariable("SEED_ADMIN_PASSWORD")
            ?? config["Seed:AdminPassword"];

        if (string.IsNullOrWhiteSpace(adminPassword))
        {
            var environment = scope.ServiceProvider.GetService<IHostEnvironment>();
            if (environment is null || !environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "Password admin seed belum diisi. Isi SEED_ADMIN_PASSWORD di environment " +
                    "atau Seed:AdminPassword di konfigurasi sebelum menjalankan aplikasi.");
            }

            // Development saja: fallback agar `dotnet run` pertama langsung jalan.
            adminPassword = "Admin123!";
        }

        const string adminEmail = "admin@demo.id";

        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new AppUser { UserName = adminEmail, Email = adminEmail, FullName = "Administrator" };
            var created = await userManager.CreateAsync(admin, adminPassword);
            if (created.Succeeded)
            {
                await userManager.AddToRoleAsync(admin, "Admin");
            }
        }

        if (!await db.Products.AnyAsync())
        {
            db.Products.AddRange(
                new Product { Name = "Kopi Gula Aren", Description = "Kopi susu gula aren 250 ml", Price = 15000, Stock = 50, IsAvailable = true },
                new Product { Name = "Teh Melati", Description = "Teh melati hangat", Price = 8000, Stock = 100, IsAvailable = true },
                new Product { Name = "Mie Goreng", Description = "Mie goreng telur", Price = 12000, Stock = 30, IsAvailable = true },
                new Product { Name = "Nasi Goreng", Description = "Nasi goreng ayam", Price = 15000, Stock = 25, IsAvailable = true },
                new Product { Name = "Es Jeruk", Description = "Es jeruk peras", Price = 7000, Stock = 80, IsAvailable = true });
            await db.SaveChangesAsync();
        }

        // FAQ contoh (Tahap 6): jawaban AI pertama kali jalan. Isinya
        // CONTOH umum — pemilik usaha WAJIB mengganti jam, cara order, dan
        // pengiriman dengan info usahanya sendiri di halaman FAQ.
        // Hanya diisi bila belum ada FAQ sama sekali.
        if (!await db.FaqDocuments.AnyAsync())
        {
            db.FaqDocuments.AddRange(
                new FaqDocument
                {
                    Question = "Jam berapa toko buka?",
                    Answer = "Halo! Kami buka setiap hari pukul 09.00–21.00 WIB. Silakan mampir atau pesan lewat chat ini.",
                    Keywords = "jam buka, operasional, buka jam berapa"
                },
                new FaqDocument
                {
                    Question = "Bagaimana cara memesan?",
                    Answer = "Untuk memesan, balas chat ini dengan nama produk dan jumlahnya. Admin kami akan buatkan order dan kirimkan kode QRIS untuk pembayaran.",
                    Keywords = "cara order, cara pesan, pesan, order"
                },
                new FaqDocument
                {
                    Question = "Apakah bisa kirim ke luar kota?",
                    Answer = "Bisa! Kami melayani pengiriman ke seluruh Indonesia. Ongkos kirim dihitung setelah alamat lengkap kami terima.",
                    Keywords = "kirim, pengiriman, luar kota, ongkir"
                });
            await db.SaveChangesAsync();
        }

        // Tahap pipeline default (Tahap 3, Blueprint Bab 2 — contoh toko
        // online / fashion): Lead - Order - Lunas - Terkirim. Hanya
        // diisi bila belum ada tahap sama sekali, supaya usaha lain yang
        // sudah mengganti labelnya tidak tertimpa saat restart.
        if (!await db.PipelineStages.AnyAsync())
        {
            var defaultStages = new[] { "Lead", "Order", "Lunas", "Terkirim" };
            for (var i = 0; i < defaultStages.Length; i++)
            {
                db.PipelineStages.Add(new PipelineStage { Name = defaultStages[i], SortOrder = i });
            }
            await db.SaveChangesAsync();
        }
    }

    // EnsureCreatedAsync tidak membuat tabel model bila database sudah
    // berisi tabel lain, misalnya skema Hangfire yang dibuat lebih dulu.
    // Karena itu keberadaan tabel aplikasi dicek eksplisit, lalu tabel
    // model dibuat langsung bila belum ada.
    private static async Task EnsureSchemaAsync(AppDbContext db)
    {
        var connection = db.Database.GetDbConnection();
        var wasClosed = connection.State != System.Data.ConnectionState.Open;
        if (wasClosed)
        {
            await connection.OpenAsync();
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT to_regclass('\"AspNetRoles\"') IS NOT NULL";
            var exists = await command.ExecuteScalarAsync() is true;
            if (!exists)
            {
                var creator = db.Database.GetService<IRelationalDatabaseCreator>();
                await creator.CreateTablesAsync();
            }
        }
        finally
        {
            if (wasClosed)
            {
                await connection.CloseAsync();
            }
        }
    }
}
