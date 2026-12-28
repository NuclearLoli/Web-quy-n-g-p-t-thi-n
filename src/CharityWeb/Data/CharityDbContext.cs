using CharityWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Data;

public class CharityDbContext(DbContextOptions<CharityDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<Pledge> Pledges => Set<Pledge>();
    public DbSet<Donation> Donations => Set<Donation>();
    public DbSet<Beneficiary> Beneficiaries => Set<Beneficiary>();
    public DbSet<Disbursement> Disbursements => Set<Disbursement>();
    public DbSet<HouseholdDisbursement> HouseholdDisbursements => Set<HouseholdDisbursement>();
    public DbSet<GovArticle> GovArticles => Set<GovArticle>();
    public DbSet<CampaignFinancialSummary> CampaignSummaries => Set<CampaignFinancialSummary>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users", "dbo");
            e.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Campaign>(e =>
        {
            e.ToTable("Campaigns", "dbo");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasOne(x => x.Creator)
                .WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Pledge>(e =>
        {
            e.ToTable("Pledges", "dbo");
            e.HasOne(x => x.Campaign)
                .WithMany(c => c.Pledges)
                .HasForeignKey(x => x.CampaignId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Donation>(e =>
        {
            e.ToTable("Donations", "dbo");
            e.HasIndex(x => x.TransferCode).IsUnique();
            e.HasOne(x => x.Campaign)
                .WithMany(c => c.Donations)
                .HasForeignKey(x => x.CampaignId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Pledge)
                .WithMany(p => p.Donations)
                .HasForeignKey(x => x.PledgeId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Beneficiary>(e =>
        {
            e.ToTable("Beneficiaries", "dbo");
            e.HasIndex(x => x.IdentityCode)
                .IsUnique()
                .HasFilter("[IdentityCode] IS NOT NULL");
        });

        modelBuilder.Entity<Disbursement>(e =>
        {
            e.ToTable("Disbursements", "dbo");
            e.HasOne(x => x.Campaign)
                .WithMany(c => c.Disbursements)
                .HasForeignKey(x => x.CampaignId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Beneficiary)
                .WithMany(b => b.Disbursements)
                .HasForeignKey(x => x.BeneficiaryId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Creator)
                .WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Approver)
                .WithMany()
                .HasForeignKey(x => x.ApprovedBy)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<HouseholdDisbursement>(e =>
        {
            e.ToTable("HouseholdDisbursements", "dbo");
            e.HasIndex(x => new { x.DisbursementId, x.BeneficiaryId }).IsUnique();
            e.HasOne(x => x.Disbursement)
                .WithMany(d => d.HouseholdDisbursements)
                .HasForeignKey(x => x.DisbursementId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Beneficiary)
                .WithMany(b => b.HouseholdDisbursements)
                .HasForeignKey(x => x.BeneficiaryId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<GovArticle>(e =>
        {
            e.ToTable("GovArticles", "dbo");
            e.HasIndex(x => x.SourceUrl).IsUnique();
        });

        modelBuilder.Entity<CampaignFinancialSummary>(e =>
        {
            e.HasNoKey();
            e.ToView("vw_CampaignFinancialSummary", "dbo");
        });
    }
}
