using System.Text.Json;
using FieldEvents.Domain.Events;
using FieldEvents.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FieldEvents.Infrastructure.Persistence;

/// <summary>The central database: ASP.NET Identity tables, events and their history. See docs/architecture.md, section 6.</summary>
public sealed class EventsDbContext(DbContextOptions<EventsDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<FieldEvent> Events => Set<FieldEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<FieldEvent>(e =>
        {
            e.ToTable("Events");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.HasIndex(x => x.Status);

            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property<byte[]>("RowVersion").IsRowVersion();

            e.ComplexProperty(x => x.Source, s =>
            {
                s.Property(p => p.Id).HasColumnName("SourceId").HasMaxLength(100);
                s.Property(p => p.Type).HasColumnName("SourceType").HasMaxLength(50);
            });
            e.ComplexProperty(x => x.Location, l =>
            {
                l.Property(p => p.Latitude).HasColumnName("Latitude").HasPrecision(9, 6);
                l.Property(p => p.Longitude).HasColumnName("Longitude").HasPrecision(9, 6);
                l.Property(p => p.Description).HasColumnName("LocationText").HasMaxLength(200);
            });

            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AssignedTechnicianId);

            // History is part of the event: hybrid columns plus JSON details (section 10.9).
            e.OwnsMany(x => x.History, h =>
            {
                h.ToTable("EventHistory", t => t.HasCheckConstraint("CK_EventHistory_Details_IsJson", "[Details] IS NULL OR ISJSON([Details]) = 1"));
                h.WithOwner().HasForeignKey("EventId");
                h.Property<int>("Id");
                h.HasKey("Id");
                h.Property(p => p.Type).HasConversion<string>().HasMaxLength(30);
                h.Property(p => p.ToStatus).HasConversion<string>().HasMaxLength(20);
                h.Property(p => p.Details).HasConversion(v => HistoryJson.Write(v), v => HistoryJson.Read(v));
                h.Property(p => p.Note).HasMaxLength(2000);
                h.HasOne<AppUser>().WithMany().HasForeignKey(p => p.ChangedByUserId);
            });
            e.Navigation(x => x.History).UsePropertyAccessMode(PropertyAccessMode.Field);
        });
    }

    private static class HistoryJson
    {
        public static string Write(HistoryDetails? details) => JsonSerializer.Serialize(details, JsonSerializerOptions.Web);
        public static HistoryDetails? Read(string json) => JsonSerializer.Deserialize<HistoryDetails>(json, JsonSerializerOptions.Web);
    }
}
