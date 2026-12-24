using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.DTOs.Macrocycles;
using StrengthPlanner.Application.DTOs.Mesocycles;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Templates;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// „Prati moj šablon" važi samo uz lični šablon (#101). Pravilo je u domenu
/// (<c>SetAllocationRule</c>), ali ga servis primenjuje na dva mesta - kad pravi blok i kad
/// generiše njegov mezociklus - i oba su se mogla vratiti uz ceo paket zelen. Generator je
/// ovde lažan: beleži šta mu je poslato i upisuje prazan mezociklus, jer blok na njega
/// pokazuje stranim ključem.
/// </summary>
public class MacrocycleAllocationTests
{
    /// <summary>
    /// Lični šablon mora da postoji i da pripada nalogu: pravi resolver (bez lažnjaka) inače
    /// odbija ključ kao nepoznat šablon.
    /// </summary>
    private static async Task<string> AddCustomTemplateAsync(SqliteDatabase database)
    {
        var templateId = Guid.NewGuid();
        await using var db = database.NewContext();
        db.UserWorkoutTemplates.Add(new UserWorkoutTemplate
        {
            Id = templateId,
            UserId = database.UserId,
            Name = "Moj šablon",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return CustomTemplateKey.For(templateId);
    }

    /// <summary>
    /// Ugrađeni blok stoji drugi, na čekanju. Prvi se generiše odmah, pa bi ga upis nazad pri
    /// generisanju ispravio i bez pravila pri pravljenju; blok na čekanju štiti samo ono.
    /// Izmereno: sa ugrađenim blokom na prvom mestu vraćanje tog mesta je ostajalo zeleno.
    /// </summary>
    [Fact]
    public async Task ABuiltInBlock_IsStoredBalanced_ACustomOneKeepsTheChoice()
    {
        using var database = new SqliteDatabase();
        var customKey = await AddCustomTemplateAsync(database);
        await using var db = database.NewContext();
        var generator = new RecordingGenerator(db);
        var service = new MacrocycleService(db, generator, new WorkoutTemplateResolver(db));

        var plan = await service.CreateAsync(database.UserId, new CreateMacrocycleRequest
        {
            Name = "Harness",
            // Današnji dan: plan sme da počne najviše godinu dana od danas (PlanStartDate).
            StartDate = DateTime.UtcNow.Date,
            Blocks =
            [
                Block(customKey, SetAllocation.FollowTemplate),
                Block("upper-lower", SetAllocation.FollowTemplate)
            ]
        });

        Assert.Equal(
            [SetAllocation.FollowTemplate, SetAllocation.TargetVolume],
            plan.Blocks.OrderBy(block => block.Order).Select(block => block.SetAllocation));
        Assert.Equal(SetAllocation.FollowTemplate, generator.Requests.Single().SetAllocation);
    }

    /// <summary>Predlog blokova za čarobnjak: uz lični šablon prati otkucane serije, uz ugrađeni balansira.</summary>
    [Fact]
    public async Task SuggestedBlocks_FollowTheLiftersOwnTemplate()
    {
        using var database = new SqliteDatabase();
        var custom = await AddCustomTemplateAsync(database);
        await using var db = database.NewContext();
        var service = new MacrocycleService(db, null!, new WorkoutTemplateResolver(db));

        var own = await service.SuggestBlocksAsync(database.UserId, 2, Goal.Hypertrophy, custom);
        var builtIn = await service.SuggestBlocksAsync(database.UserId, 2, Goal.Hypertrophy, "upper-lower");

        var maintenance = await service.SuggestBlocksAsync(database.UserId, 2, Goal.Maintenance, custom);

        Assert.All(own, block => Assert.Equal(SetAllocation.FollowTemplate, block.SetAllocation));
        Assert.All(maintenance, block => Assert.Equal(SetAllocation.TargetVolume, block.SetAllocation));
        Assert.All(builtIn, block => Assert.Equal(SetAllocation.TargetVolume, block.SetAllocation));
    }

    /// <summary>G5: plan iz godine 0001 (ili bez datuma) se ne pravi, i ništa se ne upisuje.</summary>
    [Fact]
    public async Task APlanFarFromToday_IsRefused()
    {
        using var database = new SqliteDatabase();
        await using var db = database.NewContext();
        var service = new MacrocycleService(db, new RecordingGenerator(db), new WorkoutTemplateResolver(db));

        await Assert.ThrowsAsync<MesocycleGenerationException>(() => service.CreateAsync(database.UserId, new CreateMacrocycleRequest
        {
            Name = "Godina 1",
            StartDate = DateTime.MinValue,
            Blocks = [Block("upper-lower", SetAllocation.TargetVolume)]
        }));

        await using var read = database.NewContext();
        Assert.False(await read.Macrocycles.AnyAsync());
    }

    /// <summary>
    /// Blok upisan pre pravila može da nosi „Prati moj šablon" uz ugrađeni šablon. Kad mu dođe
    /// red, generiše se balansiran, i ispravka se upisuje nazad na blok.
    /// </summary>
    [Fact]
    public async Task ABlockStoredBeforeTheRule_IsGeneratedBalanced()
    {
        using var database = new SqliteDatabase();
        Guid blockId;
        await using (var seed = database.NewContext())
        {
            var macrocycle = new Macrocycle
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                Name = "Stari plan",
                StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
                IsActive = true
            };
            var block = new MacrocycleBlock
            {
                Id = Guid.NewGuid(),
                Order = 1,
                Goal = Goal.Hypertrophy,
                TemplateKey = "upper-lower",
                SetAllocation = SetAllocation.FollowTemplate
            };
            macrocycle.Blocks.Add(block);
            seed.Macrocycles.Add(macrocycle);
            await seed.SaveChangesAsync();
            blockId = block.Id;
        }

        await using (var db = database.NewContext())
        {
            var generator = new RecordingGenerator(db);
            await new MacrocycleService(db, generator, new WorkoutTemplateResolver(db)).GetActiveAsync(database.UserId);

            Assert.Equal(SetAllocation.TargetVolume, generator.Requests.Single().SetAllocation);
        }

        await using var read = database.NewContext();
        Assert.Equal(
            SetAllocation.TargetVolume,
            (await read.MacrocycleBlocks.SingleAsync(block => block.Id == blockId)).SetAllocation);
    }

    private static CreateMacrocycleBlockDto Block(string templateKey, SetAllocation allocation)
    {
        return new CreateMacrocycleBlockDto
        {
            Goal = Goal.Hypertrophy,
            TemplateKey = templateKey,
            PeriodizationModel = PeriodizationModel.Flat,
            SetAllocation = allocation
        };
    }

    /// <summary>
    /// Beleži zahtev i upisuje prazan mezociklus u kontekst servisa. Za razliku od pravog
    /// generatora ne čuva sam, ne baca <c>MesocycleGenerationException</c> i ne upisuje nivo
    /// iskustva; test koji zavisi od bilo čega od toga mora da koristi pravi generator.
    /// </summary>
    internal sealed class RecordingGenerator : IMesocycleGenerator
    {
        private readonly AppDbContext _db;

        public RecordingGenerator(AppDbContext db)
        {
            _db = db;
        }

        public List<GenerateMesocycleRequest> Requests { get; } = [];

        public Task<MesocycleDto> GenerateAsync(
            Guid userId,
            GenerateMesocycleRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            var mesocycle = new Mesocycle
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = request.Name,
                Goal = request.Goal,
                PeriodizationModel = request.PeriodizationModel,
                SetAllocation = request.SetAllocation,
                StartDate = request.StartDate,
                IsActive = true
            };
            _db.Mesocycles.Add(mesocycle);

            return Task.FromResult(new MesocycleDto { Id = mesocycle.Id, Name = mesocycle.Name });
        }
    }
}
