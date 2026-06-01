using Microsoft.EntityFrameworkCore;
using Vertigo.Models;

namespace Vertigo.Data
{
    public class VertigoContext : DbContext
    {
        public VertigoContext(DbContextOptions<VertigoContext> options)
            : base(options) { }

        // --- TES TABLES DE BASE ET AVANCÉES ---
        public DbSet<Utilisateur> Utilisateur { get; set; }
        public DbSet<Boutique> Boutique { get; set; }
        public DbSet<Commande> Commande { get; set; }
        public DbSet<Panier> Panier { get; set; }
        public DbSet<RecurringSubscription> Subscriptions => Set<RecurringSubscription>();
        public DbSet<ReservationAttempt> Attempts => Set<ReservationAttempt>();

        // --- SES AJOUTS INJECTÉS PROPREMENT ---
        public DbSet<Favorite> Favorite { get; set; }
        public DbSet<DealFavorite> DealFavorite { get; set; }
        public DbSet<Avis> Avis { get; set; }
        public DbSet<ClientRating> ClientRating { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // ==========================================
            // LOGIQUE DE COMMANDE (COMMUNE)
            // ==========================================
            modelBuilder.Entity<Commande>()
                .HasOne(c => c.Client)
                .WithMany()
                .HasForeignKey(c => c.ClientID)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Commande>()
                .HasOne(c => c.Panier)
                .WithMany()
                .HasForeignKey(c => c.PanierID)
                .OnDelete(DeleteBehavior.NoAction);

            // ==========================================
            // TON CODE PROPRE (ABONNEMENTS & LOGS)
            // ==========================================
            modelBuilder.Entity<RecurringSubscription>()
                .HasOne(s => s.Boutique)
                .WithMany()
                .HasForeignKey(s => s.BoutiqueId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<RecurringSubscription>()
                .HasOne(s => s.Utilisateur)
                .WithMany()
                .HasForeignKey(s => s.UtilisateurId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<RecurringSubscription>()
                .Property(s => s.TargetTime)
                .HasColumnType("time");

            modelBuilder.Entity<ReservationAttempt>()
                .Property(a => a.OriginalPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<ReservationAttempt>()
                .Property(a => a.DiscountedPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<RecurringSubscription>()
                .Property(s => s.TargetDay)
                .HasConversion<int>();

            // ==========================================
            // SES CONFIGURATIONS (FAVORIS, AVIS & RATINGS)
            // ==========================================
            // 1. Favoris Boutiques
            modelBuilder.Entity<Favorite>()
                .HasOne(f => f.User)
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Favorite>()
                .HasOne(f => f.Boutique)
                .WithMany()
                .HasForeignKey(f => f.BoutiqueId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Favorite>()
                .HasIndex(f => new { f.UserId, f.BoutiqueId })
                .IsUnique();

            // 2. Favoris Paniers (Deals)
            modelBuilder.Entity<DealFavorite>()
                .HasOne(f => f.User)
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<DealFavorite>()
                .HasOne(f => f.Panier)
                .WithMany()
                .HasForeignKey(f => f.PanierId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<DealFavorite>()
                .HasIndex(f => new { f.UserId, f.PanierId })
                .IsUnique();

            // 3. Avis clients
            modelBuilder.Entity<Avis>()
                .HasOne(a => a.Boutique)
                .WithMany()
                .HasForeignKey(a => a.BoutiqueId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Avis>()
                .HasOne(a => a.Utilisateur)
                .WithMany()
                .HasForeignKey(a => a.UtilisateurId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Avis>()
                .HasIndex(a => new { a.UtilisateurId, a.BoutiqueId })
                .IsUnique();

            // 4. Notes des clients par les Gérants
            modelBuilder.Entity<ClientRating>()
                .HasOne(r => r.Gerant)
                .WithMany()
                .HasForeignKey(r => r.GerantId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<ClientRating>()
                .HasOne(r => r.Client)
                .WithMany()
                .HasForeignKey(r => r.ClientId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<ClientRating>()
                .HasIndex(r => new { r.GerantId, r.ClientId })
                .IsUnique();
        }
    }
}