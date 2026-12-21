
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Data
{
    public class BazaContext : DbContext
    {
        public BazaContext(DbContextOptions<BazaContext> options)
            : base(options)
        {
        }

        public DbSet<Uporabnik> Uporabniki { get; set; }

        public DbSet<Predstava> Predstave { get; set; }

        public DbSet<Termin> Termini { get; set; }

        public DbSet<VrstaDvorane> VrsteDvoran { get; set; }

        public DbSet<ZasedenSedez> ZasedeniSedezi { get; set; }

        public DbSet<ZacasnaRezervacija> ZacasneRezervacije { get; set; }

        public DbSet<Nakup> Nakupi { get; set; }

        public DbSet<KupljenaKarta> KupljeneKarte { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Uporabnik>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<Uporabnik>()
                .Property(u => u.Vloga)
                .HasDefaultValue("Uporabnik");

            modelBuilder.Entity<Uporabnik>()
                .Property(u => u.Aktiven)
                .HasDefaultValue(true);

            modelBuilder.Entity<Termin>()
                .HasOne<Predstava>()
                .WithMany()
                .HasForeignKey(t => t.PredstavaId);
            // En sedez je lahko na terminu zaseden samo enkrat
            modelBuilder.Entity<ZasedenSedez>()
                .HasIndex(z => new { z.TerminId, z.Vrsta, z.Sedez })
                .IsUnique();

            modelBuilder.Entity<ZasedenSedez>()
                .HasOne<Termin>()
                .WithMany()
                .HasForeignKey(z => z.TerminId);

            // En sedez je lahko na terminu zacasno rezerviran samo enkrat
            modelBuilder.Entity<ZacasnaRezervacija>()
                .HasIndex(r => new { r.TerminId, r.Vrsta, r.Sedez })
                .IsUnique();

            modelBuilder.Entity<ZacasnaRezervacija>()
                .Property(r => r.VrstaKarte)
                .HasDefaultValue("redna");

            modelBuilder.Entity<ZacasnaRezervacija>()
                .HasOne<Termin>()
                .WithMany()
                .HasForeignKey(r => r.TerminId);

            modelBuilder.Entity<ZacasnaRezervacija>()
                .HasOne<Uporabnik>()
                .WithMany()
                .HasForeignKey(r => r.UporabnikId);

            modelBuilder.Entity<Nakup>()
                .HasOne<Uporabnik>()
                .WithMany()
                .HasForeignKey(n => n.UporabnikId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Nakup>()
                .HasMany(n => n.Karte)
                .WithOne()
                .HasForeignKey(k => k.NakupId);

            // Vsaka karta ima svojo unikatno kodo (QR koda e-karte)
            modelBuilder.Entity<KupljenaKarta>()
                .HasIndex(k => k.Koda)
                .IsUnique();

            modelBuilder.Entity<KupljenaKarta>()
                .HasOne<Termin>()
                .WithMany()
                .HasForeignKey(k => k.TerminId)
                .OnDelete(DeleteBehavior.SetNull);

            // Postavitev dvoran (razlicno stevilo sedezev po vrstah)
            modelBuilder.Entity<VrstaDvorane>().HasData(
                new VrstaDvorane { Id = 1, Dvorana = "Velika dvorana", StevilkaVrste = 1, SteviloSedezev = 10, Kategorija = "VIP" },
                new VrstaDvorane { Id = 2, Dvorana = "Velika dvorana", StevilkaVrste = 2, SteviloSedezev = 12, Kategorija = "VIP" },
                new VrstaDvorane { Id = 3, Dvorana = "Velika dvorana", StevilkaVrste = 3, SteviloSedezev = 14 },
                new VrstaDvorane { Id = 4, Dvorana = "Velika dvorana", StevilkaVrste = 4, SteviloSedezev = 14 },
                new VrstaDvorane { Id = 5, Dvorana = "Velika dvorana", StevilkaVrste = 5, SteviloSedezev = 16, Kategorija = "Balkon" },
                new VrstaDvorane { Id = 6, Dvorana = "Mala dvorana", StevilkaVrste = 1, SteviloSedezev = 8, Kategorija = "VIP" },
                new VrstaDvorane { Id = 7, Dvorana = "Mala dvorana", StevilkaVrste = 2, SteviloSedezev = 8 },
                new VrstaDvorane { Id = 8, Dvorana = "Mala dvorana", StevilkaVrste = 3, SteviloSedezev = 10 },
                new VrstaDvorane { Id = 9, Dvorana = "Mala dvorana", StevilkaVrste = 4, SteviloSedezev = 10 }
            );
        }
    }
}
