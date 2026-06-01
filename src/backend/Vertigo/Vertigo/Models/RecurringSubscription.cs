using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Vertigo.Models
{
    [Index(nameof(Status), nameof(TargetDay), Name = "IX_Subscription_Status_TargetDay")]
    public class RecurringSubscription
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public int UtilisateurId { get; set; }

        [Required]
        public int BoutiqueId { get; set; }

        [Required]
        public DayOfWeek TargetDay { get; set; }

        [Required]
        public TimeSpan TargetTime { get; set; }

        [Required]
        public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;

        public int FailureCount { get; set; } = 0;
        public int MaxFailures { get; set; } = 3;

        public DateTime? LastAttemptAt { get; set; }
        public DateTime? LastSuccessAt { get; set; }
        public string? LastFailureReason { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? CancelledAt { get; set; }

        // Navigation
        [ForeignKey(nameof(BoutiqueId))]
        public virtual Boutique? Boutique { get; set; }

        [ForeignKey(nameof(UtilisateurId))]
        public virtual Utilisateur? Utilisateur { get; set; }
    }

    public enum SubscriptionStatus
    {
        Active = 0,
        Processing = 1,
        Reserved = 2,
        Failed = 3,
        Suspended = 4,
        Cancelled = 5
    }
    [Index(nameof(SubscriptionId), Name = "IX_ReservationAttempt_SubscriptionId")]
    public class ReservationAttempt
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public Guid SubscriptionId { get; set; }

        [Required]
        public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;

        [Required]
        public bool Success { get; set; }

        public string? FailureReason { get; set; }
        public Guid? ReservedOfferId { get; set; }

        [Required]
        public int AttemptNumber { get; set; }
        
        [Column(TypeName = "decimal(18,2)")]
        public decimal? OriginalPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? DiscountedPrice { get; set; }

        public int? AppliedDiscountPercentage { get; set; }
    }
}