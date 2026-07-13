using BimPulse.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace BimPulse.Infrastructure.Data;

public class BimPulseDbContext(DbContextOptions<BimPulseDbContext> options) : DbContext(options)
{
    public DbSet<Signal> Signals => Set<Signal>();
    public DbSet<Source> Sources => Set<Source>();
    public DbSet<IngestionRun> IngestionRuns => Set<IngestionRun>();
    public DbSet<IngestionLogEntry> IngestionLogEntries => Set<IngestionLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Signal>()
            .HasIndex(s => s.Url)
            .IsUnique();

        modelBuilder.Entity<Signal>()
            .HasIndex(s => s.ContentHash);

        modelBuilder.Entity<Signal>()
            .HasOne(s => s.Source)
            .WithMany(src => src.Signals)
            .HasForeignKey(s => s.SourceId);

        modelBuilder.Entity<Signal>()
            .HasOne(s => s.DuplicateOfSignal)
            .WithMany()
            .HasForeignKey(s => s.DuplicateOfSignalId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<IngestionLogEntry>()
            .HasOne(l => l.IngestionRun)
            .WithMany(r => r.LogEntries)
            .HasForeignKey(l => l.IngestionRunId);

        modelBuilder.Entity<IngestionLogEntry>()
            .HasOne(l => l.Source)
            .WithMany()
            .HasForeignKey(l => l.SourceId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
