using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.State;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Companies;

public enum MediaFormat { Game = 1, Comic = 2 }

public enum MediaProjectStatus { InProduction = 1, Ready = 2, Released = 3, Canceled = 4 }

public readonly record struct MediaTerms(int Days, long DailyWage, long LicenseFee, long OriginalOffer, long AdaptationOffer)
{
    public long GrossOffer(bool adaptation) => adaptation ? AdaptationOffer : OriginalOffer;
}

public sealed record MediaProject(EmploymentContractId ContractId, string Title, MediaFormat Format, long StartDay,
    long? LicenseExpiryDay, bool UsesOwnedRights, int PaidDays, MediaProjectStatus Status, long? ClosedDay)
{
    public bool IsLicensed => LicenseExpiryDay.HasValue;
    public bool IsAdaptation => IsLicensed || UsesOwnedRights;
    public bool IsOpen => ClosedDay is null;
}

/// <summary>A locally owned studio taking one commissioned project at a time.</summary>
public sealed class MediaBusiness(PersonId ownerId, PersonId developerId, PersonId illustratorId,
    CompanyId distributorId, CompanyId licensorId, CompanyId acquisitionTargetId)
{
    public const long InitialCapital = 20000;
    public const long CapitalContribution = 10000;
    public const long AcquisitionPrice = 18000;
    public const int LicenseDays = 5;
    public const int RoyaltyPercent = 15;
    public const int MaxTitleLength = 60;
    public const string Franchise = "Marés de Ferro";
    public static readonly JobRoleCode DeveloperRole = JobRoleCode.FromString("studio-developer");
    public static readonly JobRoleCode IllustratorRole = JobRoleCode.FromString("studio-illustrator");

    private readonly List<MediaProject> _projects = [];

    public PersonId OwnerId { get; } = ownerId;
    public PersonId DeveloperId { get; } = developerId;
    public PersonId IllustratorId { get; } = illustratorId;
    public CompanyId DistributorId { get; } = distributorId;
    public CompanyId LicensorId { get; } = licensorId;
    public CompanyId AcquisitionTargetId { get; } = acquisitionTargetId;
    public long? AcquiredOnDay { get; private set; }
    public CompanyId StudioId { get; private set; }
    public JobPositionId GamePositionId { get; private set; }
    public JobPositionId ComicPositionId { get; private set; }
    public IReadOnlyList<MediaProject> Projects => _projects;
    public MediaProject? OpenProject => _projects.LastOrDefault() is { IsOpen: true } project ? project : null;

    public static MediaTerms TermsFor(MediaFormat format) => format switch
    {
        MediaFormat.Game => new MediaTerms(3, 4500, 3000, 21000, 30000),
        MediaFormat.Comic => new MediaTerms(2, 3500, 2200, 13000, 19000),
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    public static long RoyaltyFor(MediaProject project) => project.IsLicensed
        ? TermsFor(project.Format).AdaptationOffer * RoyaltyPercent / 100 : 0;

    public void Found(SimulationEngine engine, PersonId owner, string name)
    {
        var state = Authorize(engine, owner);
        if (!StudioId.IsNone)
        {
            throw new InvalidOperationException("Você já tem um estúdio nesta partida.");
        }

        ArgumentNullException.ThrowIfNull(name);
        name = name.Trim();
        if (name.Length is 0 or > Company.MaxNameLength)
        {
            throw new ArgumentException("Escolha um nome para o estúdio.", nameof(name));
        }

        var ledger = state.MoneyLedger;
        var wallet = SettlementAccounts.ForOwner(state, owner.EntityId);
        var capital = new Money(InitialCapital, ledger.Currency);
        if (ledger.GetBalance(wallet) < capital)
        {
            throw new InvalidOperationException("Saldo insuficiente para abrir o estúdio. Trabalhe um turno para juntar capital.");
        }

        RequireIdCapacity(engine, 4);
        var companyId = new CompanyId(engine.EntityIds.Allocate());
        var treasury = new AccountId(engine.EntityIds.Allocate());
        var gamePosition = new JobPositionId(engine.EntityIds.Allocate());
        var comicPosition = new JobPositionId(engine.EntityIds.Allocate());
        ledger.CreateAccount(treasury, companyId.EntityId);
        state.Companies.CreateCompany(new Company(companyId, name, treasury), ledger);
        state.Companies.AddPosition(new JobPosition(gamePosition, companyId, DeveloperRole,
            new CompensationTerms(TermsFor(MediaFormat.Game).DailyWage, 1, ledger.Currency)));
        state.Companies.AddPosition(new JobPosition(comicPosition, companyId, IllustratorRole,
            new CompensationTerms(TermsFor(MediaFormat.Comic).DailyWage, 1, ledger.Currency)));
        ledger.Transfer(wallet, treasury, capital);
        (StudioId, GamePositionId, ComicPositionId) = (companyId, gamePosition, comicPosition);
    }

    public void Invest(SimulationEngine engine, PersonId owner)
    {
        var state = Authorize(engine, owner);
        var wallet = SettlementAccounts.ForOwner(state, owner.EntityId);
        var treasury = StudioTreasury(state);
        var amount = new Money(CapitalContribution, state.MoneyLedger.Currency);
        if (state.MoneyLedger.GetBalance(wallet) < amount)
        {
            throw new InvalidOperationException("Saldo pessoal insuficiente para o aporte.");
        }

        state.MoneyLedger.Transfer(wallet, treasury, amount);
    }

    public bool OwnsAdaptationRights(MediaFormat format) => AcquiredOnDay is not null && format == MediaFormat.Comic;

    public void Acquire(SimulationEngine engine, PersonId owner)
    {
        var state = Authorize(engine, owner);
        var treasury = StudioTreasury(state);
        if (AcquiredOnDay is not null || OpenProject is not null)
        {
            throw new InvalidOperationException("A aquisição só está disponível uma vez, entre projetos.");
        }

        var seller = SettlementAccounts.ForOwner(state, LicensorId.EntityId);
        _ = SettlementAccounts.ForOwner(state, AcquisitionTargetId.EntityId);
        var price = new Money(AcquisitionPrice, state.MoneyLedger.Currency);
        if (state.MoneyLedger.GetBalance(treasury) < price)
        {
            throw new InvalidOperationException("Caixa insuficiente para comprar o estúdio e os direitos de quadrinhos.");
        }

        state.MoneyLedger.Transfer(treasury, seller, price);
        AcquiredOnDay = Day(engine);
    }

    public void Start(SimulationEngine engine, PersonId owner, string title, MediaFormat format, bool adapt)
    {
        var state = Authorize(engine, owner);
        var treasury = StudioTreasury(state);
        if (OpenProject is not null)
        {
            throw new InvalidOperationException("Conclua ou cancele o projeto em andamento.");
        }

        ArgumentNullException.ThrowIfNull(title);
        title = title.Trim();
        if (title.Length is 0 or > MaxTitleLength)
        {
            throw new ArgumentException("Dê ao projeto um título de até 60 caracteres.", nameof(title));
        }

        var terms = TermsFor(format);
        bool ownsRights = adapt && OwnsAdaptationRights(format);
        bool needsLicense = adapt && !ownsRights;
        var (candidate, positionId) = format == MediaFormat.Game ? (DeveloperId, GamePositionId) : (IllustratorId, ComicPositionId);
        var position = state.Companies.GetPosition(positionId);
        if (position.IsNone || position.CompanyId != StudioId || state.Employment.IsPositionOccupied(positionId)
            || state.Employment.GetActiveContractsForPerson(candidate).Any())
        {
            throw new InvalidOperationException("A vaga ou a pessoa responsável por este projeto está indisponível.");
        }

        var ledger = state.MoneyLedger;
        var fee = new Money(needsLicense ? terms.LicenseFee : 0, ledger.Currency);
        var budget = position.GetPayAmount() * terms.Days + fee;
        if (ledger.GetBalance(treasury) < budget)
        {
            throw new InvalidOperationException("O caixa do estúdio precisa cobrir a equipe e a licença do projeto.");
        }

        long day = Day(engine);
        long? expires = needsLicense ? checked(day + LicenseDays) : null;
        var licensor = SettlementAccounts.ForOwner(state, LicensorId.EntityId);
        _ = SettlementAccounts.ForOwner(state, candidate.EntityId);
        RequireIdCapacity(engine, 1);
        engine.Commands.Dispatch(new HirePersonCommand { PersonId = candidate, JobPositionId = positionId, StartDayIndex = day });
        var contract = state.Employment.GetActiveContractsForPerson(candidate).Single();
        if (!fee.IsZero)
        {
            ledger.Transfer(treasury, licensor, fee);
        }

        _projects.Add(new MediaProject(contract.Id, title, format, day, expires, ownsRights, 0, MediaProjectStatus.InProduction, null));
    }

    public (Money Gross, Money Royalty) Release(SimulationEngine engine, PersonId owner)
    {
        var state = Authorize(engine, owner);
        if (OpenProject is not { Status: MediaProjectStatus.Ready } project)
        {
            throw new InvalidOperationException("O projeto precisa ficar pronto antes do lançamento.");
        }

        long day = Day(engine);
        if (project.LicenseExpiryDay is { } expiry && day >= expiry)
        {
            throw new InvalidOperationException("A licença expirou. Cancele este projeto e negocie uma nova licença em outro.");
        }

        var ledger = state.MoneyLedger;
        var treasury = StudioTreasury(state);
        var buyer = SettlementAccounts.ForOwner(state, DistributorId.EntityId);
        var rightsHolder = SettlementAccounts.ForOwner(state, LicensorId.EntityId);
        var gross = new Money(TermsFor(project.Format).GrossOffer(project.IsAdaptation), ledger.Currency);
        var royalty = new Money(RoyaltyFor(project), ledger.Currency);
        if (ledger.GetBalance(buyer) < gross)
        {
            throw new InvalidOperationException("A distribuidora está sem caixa para comprar o lançamento.");
        }

        ledger.Transfer(buyer, treasury, gross - royalty);
        if (!royalty.IsZero)
        {
            ledger.Transfer(buyer, rightsHolder, royalty);
        }

        _projects[^1] = project with { Status = MediaProjectStatus.Released, ClosedDay = day };
        return (gross, royalty);
    }

    public void Cancel(SimulationEngine engine, PersonId owner)
    {
        var state = Authorize(engine, owner);
        var project = OpenProject ?? throw new InvalidOperationException("Não há projeto em andamento.");
        long day = Day(engine);
        if (state.Employment.GetContract(project.ContractId).IsActive)
        {
            state.Employment.TerminateContract(project.ContractId, day);
        }

        _projects[^1] = project with { Status = MediaProjectStatus.Canceled, ClosedDay = day };
    }

    internal void AdvanceProduction(EmploymentState employment, long day)
    {
        if (OpenProject is not { Status: MediaProjectStatus.InProduction } project
            || day <= project.StartDay || !employment.GetContract(project.ContractId).IsActive
            || employment.GetPayrollState(project.ContractId) is not { AccruedUnpaidWagesMinorUnits: 0 } payroll
            || payroll.NextPayDayIndex - 1 != day)
        {
            return;
        }

        int days = project.PaidDays + 1;
        if (days == TermsFor(project.Format).Days)
        {
            employment.TerminateContract(project.ContractId, day);
            _projects[^1] = project with { PaidDays = days, Status = MediaProjectStatus.Ready };
        }
        else
        {
            _projects[^1] = project with { PaidDays = days };
        }
    }

    private AccountId StudioTreasury(SimulationState state) => StudioId.IsNone
        ? throw new InvalidOperationException("Abra seu estúdio primeiro.") : SettlementAccounts.ForOwner(state, StudioId.EntityId);

    private SimulationState Authorize(SimulationEngine engine, PersonId owner) =>
        ReferenceEquals(engine.State.Media, this) && owner == OwnerId ? engine.State
            : throw new InvalidOperationException("Somente o proprietário pode administrar esse estúdio.");

    private static long Day(SimulationEngine engine) => engine.Clock.Current.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds;

    private static void RequireIdCapacity(SimulationEngine engine, int count)
    {
        if (engine.EntityIds.NextValue > long.MaxValue - count)
        {
            throw new InvalidOperationException("O mundo atingiu o limite de entidades.");
        }
    }

    internal void Restore(CompanyId studio, JobPositionId game, JobPositionId comic, long? acquiredOnDay, IEnumerable<MediaProject> projects)
    {
        (StudioId, GamePositionId, ComicPositionId) = (studio, game, comic);
        AcquiredOnDay = acquiredOnDay;
        _projects.AddRange(projects);
    }

    internal MediaBusiness Clone()
    {
        var copy = new MediaBusiness(OwnerId, DeveloperId, IllustratorId, DistributorId, LicensorId, AcquisitionTargetId);
        copy.Restore(StudioId, GamePositionId, ComicPositionId, AcquiredOnDay, _projects);
        return copy;
    }
}
