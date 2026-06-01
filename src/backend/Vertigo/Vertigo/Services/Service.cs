using Microsoft.EntityFrameworkCore;
using Vertigo.Data;
using Vertigo.Models;

namespace Vertigo.Services
{
    public class Service
    {
        private readonly VertigoContext _db;
        private readonly IVertigoApiClient _vertigoApi;
        private readonly INotificationService _notificationService;
        private readonly ILogger<Service> _logger;

        public Service(
            VertigoContext db,
            IVertigoApiClient vertigoApi,
            INotificationService notificationService,
            ILogger<Service> logger)
        {
            _db = db;
            _vertigoApi = vertigoApi;
            _notificationService = notificationService;
            _logger = logger;
        }

        public async Task ProcessSubscriptionAsync(
            RecurringSubscription subscription, CancellationToken ct)
        {
            // Correction Bug de Date : On base tout sur la date UTC pure pour la cohérence en base de données
            var todayUtc = DateTime.UtcNow.Date;

            var attemptNumber = await _db.Attempts
                .CountAsync(a => a.SubscriptionId == subscription.Id
                              && a.AttemptedAt.Date == todayUtc, ct) + 1;

            subscription.Status = SubscriptionStatus.Processing;
            subscription.LastAttemptAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            _logger.LogDebug("Processing subscription {Id}, attempt #{Num}",
                subscription.Id, attemptNumber);

            // 1. Vérifier disponibilité
            var basket = await _vertigoApi.GetAvailableBasketAsync(subscription.BoutiqueId, ct);

            if (basket == null || !basket.IsAvailable)
            {
                await HandleFailureAsync(subscription,
                    "Aucun panier disponible", attemptNumber, todayUtc, ct);
                return;
            }

            // 2. Réserver
            subscription.Status = SubscriptionStatus.Reserved;
            subscription.FailureCount = 0;
            subscription.LastSuccessAt = DateTime.UtcNow;
            subscription.LastFailureReason = null;

            // Protection division par zéro au cas où le prix d'origine est 0
            var discountPct = basket.OriginalPrice > 0
                ? (int)Math.Round(((basket.OriginalPrice - basket.DiscountedPrice) / basket.OriginalPrice) * 100)
                : 0;

            _db.Attempts.Add(new ReservationAttempt
            {
                SubscriptionId = subscription.Id,
                Success = true,
                ReservedOfferId = basket.Id,
                AttemptNumber = attemptNumber,
                OriginalPrice = basket.OriginalPrice,
                DiscountedPrice = basket.DiscountedPrice,
                AppliedDiscountPercentage = discountPct,
                AttemptedAt = DateTime.UtcNow // Explicite pour correspondre à notre filtre de date UTC
            });

            await _db.SaveChangesAsync(ct);

            _logger.LogInformation("Subscription {Id} reserved basket {BasketId}",
                subscription.Id, basket.Id);

            // Notification (Heure locale calculée proprement à l'affichage via AddHours si nécessaire)
            var localPickupTime = basket.PickupTime.AddHours(2);

            await _notificationService.SendAsync(
                subscription.UtilisateurId,
                "Panier réservé !",
                $"Votre panier est réservé. " +
                $"Prix : {basket.DiscountedPrice}€ (au lieu de {basket.OriginalPrice}€). " +
                $"Retrait à partir de {localPickupTime:HH:mm}.");
        }

        private async Task HandleFailureAsync(
            RecurringSubscription subscription,
            string reason,
            int attemptNumber,
            DateTime todayUtc,
            CancellationToken ct)
        {
            subscription.FailureCount++;
            subscription.LastFailureReason = reason;
            subscription.Status = SubscriptionStatus.Failed;

            _db.Attempts.Add(new ReservationAttempt
            {
                SubscriptionId = subscription.Id,
                Success = false,
                FailureReason = reason,
                AttemptNumber = attemptNumber,
                AttemptedAt = DateTime.UtcNow // Utilisation de UTC pur
            });

            if (subscription.FailureCount >= subscription.MaxFailures)
            {
                subscription.Status = SubscriptionStatus.Suspended;
                _logger.LogWarning("Subscription {Id} suspended after {Count} failures",
                    subscription.Id, subscription.FailureCount);
            }
            else
            {
                _logger.LogInformation("Subscription {Id} failed ({Count}/{Max}) - will retry",
                    subscription.Id, subscription.FailureCount, subscription.MaxFailures);
            }

            await _db.SaveChangesAsync(ct);

            if (subscription.Status == SubscriptionStatus.Suspended)
            {
                await _notificationService.SendAsync(
                    subscription.UtilisateurId,
                    "Abonnement suspendu",
                    $"Votre abonnement a été suspendu après {subscription.MaxFailures} échecs. " +
                    "Reconnectez-vous pour le réactiver.");
            }
        }
    }

    public class VertigoBasket
    {
        public Guid Id { get; set; } // Ajusté en Guid si l'offre en base utilise un unique ID
        public int BoutiqueId { get; set; }
        public bool IsAvailable { get; set; }
        public decimal OriginalPrice { get; set; }
        public decimal DiscountedPrice { get; set; }
        public DateTime PickupTime { get; set; }
    }

    // INTERFACES CORRIGÉES : Utilisation de int pour correspondre aux modèles
    public interface IVertigoApiClient
    {
        Task<VertigoBasket?> GetAvailableBasketAsync(int boutiqueId, CancellationToken ct);
    }

    public interface INotificationService
    {
        Task SendAsync(int utilisateurId, string title, string message);
    }
}