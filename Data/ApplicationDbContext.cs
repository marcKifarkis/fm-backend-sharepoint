using Microsoft.EntityFrameworkCore;
using DmsSharePointApi.Models;

namespace DmsSharePointApi.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; } = null!;
        public DbSet<Committee> Committees { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Committee>(entity =>
            {
                entity.HasKey(e => e.CommitteeId);
                entity.Property(e => e.CommitteeName).HasMaxLength(200).IsRequired();
                entity.Property(e => e.Description).HasMaxLength(1000);
                entity.Property(e => e.IconKey).HasMaxLength(80);
                entity.Property(e => e.ColorHex).HasMaxLength(20);
                entity.Property(e => e.IsActive).HasDefaultValue(true);

                entity.HasOne(c => c.ParentCommittee)
                      .WithMany(c => c.SubCommittees)
                      .HasForeignKey(c => c.ParentCommitteeId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<User>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).HasMaxLength(200);
                entity.Property(e => e.Email).HasMaxLength(320);
                entity.Property(e => e.Oid).HasMaxLength(100);
                entity.Property(e => e.Role).HasMaxLength(50).HasDefaultValue("User");
                entity.HasIndex(e => e.Email);
                entity.HasIndex(e => e.Oid).IsUnique().HasFilter("[Oid] IS NOT NULL");

                entity.HasOne(u => u.Committee)
                      .WithMany(c => c.Users)
                      .HasForeignKey(u => u.CommitteeId)
                      .OnDelete(DeleteBehavior.SetNull);
            });
        }
    }
}
