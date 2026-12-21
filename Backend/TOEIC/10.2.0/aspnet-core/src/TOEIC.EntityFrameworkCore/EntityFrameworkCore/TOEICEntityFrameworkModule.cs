using Abp.EntityFrameworkCore.Configuration;
using Abp.Modules;
using Abp.Reflection.Extensions;
using Abp.Zero.EntityFrameworkCore;
using TOEIC.EntityFrameworkCore.Seed;

namespace TOEIC.EntityFrameworkCore;

[DependsOn(
    typeof(TOEICCoreModule),
    typeof(AbpZeroCoreEntityFrameworkCoreModule))]
public class TOEICEntityFrameworkModule : AbpModule
{
    /* Used it tests to skip dbcontext registration, in order to use in-memory database of EF Core */
    public bool SkipDbContextRegistration { get; set; }

    public bool SkipDbSeed { get; set; }

    public override void PreInitialize()
    {
        if (!SkipDbContextRegistration)
        {
            Configuration.Modules.AbpEfCore().AddDbContext<TOEICDbContext>(options =>
            {
                if (options.ExistingConnection != null)
                {
                    TOEICDbContextConfigurer.Configure(options.DbContextOptions, options.ExistingConnection);
                }
                else
                {
                    TOEICDbContextConfigurer.Configure(options.DbContextOptions, options.ConnectionString);
                }
            });
        }
    }

    public override void Initialize()
    {
        IocManager.RegisterAssemblyByConvention(typeof(TOEICEntityFrameworkModule).GetAssembly());
    }

    public override void PostInitialize()
    {
        if (!SkipDbSeed)
        {
            try
            {
                SeedHelper.SeedHostDb(IocManager);
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 208)
            {
                // Database was created from Backend/script.sql without ABP system tables (AbpEditions, etc.).
                // Skip ABP host seeding so the TOEIC API can run directly on TOEIC_Reading_DB.
            }
        }
    }
}
