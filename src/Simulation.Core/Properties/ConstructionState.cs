using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.State;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Core.Properties;

public enum ConstructionPlan { House = 1, Shop = 2, Renovation = 3 }

public readonly record struct ConstructionTerms(int Days, int MaterialsPerDay);

public sealed record ConstructionSite(PropertyId PropertyId, ConstructionPlan Plan, long StartedDay, int Progress, EmploymentContractId Crew);

/// <summary>Tracks the local developer, materials supply and its active job site.</summary>
public sealed class ConstructionState(PersonId ownerId, PersonId builderId, CompanyId supplierId, CompanyId houseBuyerId,
    PropertyId firstLotId, PropertyId secondLotId)
{
    public const long InitialCapital = 30000;
    public const long AdditionalCapital = 10000;
    public const long MaterialPrice = 2000;
    public const long DailyWage = 3500;
    public const long DailyRent = 1000;
    public const int RentDays = 6;
    public const int TotalMaterials = 48;
    public const int MaxSupplierStock = 20;
    private const int InitialSupplierStock = 6;
    private const int BasicShelfCapacity = 12;
    public static readonly JobRoleCode BuilderRole = JobRoleCode.FromString("building-trades");

    public PersonId OwnerId { get; } = ownerId;
    public PersonId BuilderId { get; } = builderId;
    public CompanyId SupplierId { get; } = supplierId;
    public CompanyId HouseBuyerId { get; } = houseBuyerId;
    public PropertyId FirstLotId { get; } = firstLotId;
    public PropertyId SecondLotId { get; } = secondLotId;
    public CompanyId CompanyId { get; private set; }
    public JobPositionId BuilderPositionId { get; private set; }
    public int SupplierStock { get; private set; } = InitialSupplierStock;
    public int SupplierReserve { get; private set; } = TotalMaterials - InitialSupplierStock;
    public int Materials { get; private set; }
    public int MaterialsUsed => TotalMaterials - SupplierReserve - SupplierStock - Materials;
    public ConstructionSite? Site { get; private set; }

    public static ConstructionTerms TermsFor(ConstructionPlan plan) => plan switch
    {
        ConstructionPlan.House => new(2, 2),
        ConstructionPlan.Shop => new(3, 2),
        ConstructionPlan.Renovation => new(1, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(plan)),
    };

    public bool HasDepot(PropertiesState properties) =>
        IsSupplierDepot(properties.GetProperty(FirstLotId)) || IsSupplierDepot(properties.GetProperty(SecondLotId));

    private bool IsSupplierDepot(ResidentialProperty? property) =>
        property is { Use: PropertyUse.Commercial } && property.OwnerId == SupplierId.EntityId;

    public void Found(SimulationEngine engine, PersonId owner, string name)
    {
        var state = Authorize(engine, owner);
        if (!CompanyId.IsNone)
        {
            throw new InvalidOperationException("Você já tem uma construtora.");
        }

        ArgumentNullException.ThrowIfNull(name);
        name = name.Trim();
        if (name.Length is 0 or > Company.MaxNameLength)
        {
            throw new ArgumentException("Escolha um nome para a construtora.", nameof(name));
        }

        var wallet = SettlementAccounts.ForOwner(state, owner.EntityId);
        var capital = Amount(state, InitialCapital);
        if (state.MoneyLedger.GetBalance(wallet) < capital)
        {
            throw new InvalidOperationException("Junte o capital inicial antes de abrir a construtora.");
        }

        RequireIdCapacity(engine, 3);
        var company = new CompanyId(engine.EntityIds.Allocate());
        var treasury = new AccountId(engine.EntityIds.Allocate());
        var job = new JobPositionId(engine.EntityIds.Allocate());
        state.MoneyLedger.CreateAccount(treasury, company.EntityId);
        state.Companies.CreateCompany(new Company(company, name, treasury), state.MoneyLedger);
        state.Companies.AddPosition(new JobPosition(job, company, BuilderRole,
            new CompensationTerms(DailyWage, 1, capital.Currency)));
        state.MoneyLedger.Transfer(wallet, treasury, capital);
        (CompanyId, BuilderPositionId) = (company, job);
    }

    public void Invest(SimulationEngine engine, PersonId owner)
    {
        var state = Authorize(engine, owner);
        var wallet = SettlementAccounts.ForOwner(state, owner.EntityId);
        Pay(state, wallet, Treasury(state), Amount(state, AdditionalCapital), "Sua carteira tem saldo insuficiente para o aporte.");
    }

    public void BuyLot(SimulationEngine engine, PersonId owner, PropertyId id)
    {
        var state = Authorize(engine, owner);
        _ = Treasury(state);
        var property = RequireLot(state, id);
        if (property.Use != PropertyUse.VacantLot)
        {
            throw new InvalidOperationException("Selecione um terreno vazio anunciado para venda.");
        }

        var market = state.RealEstateMarket!;
        var price = market.GetAskingPrice(id);
        if (state.MoneyLedger.GetBalance(Treasury(state)) < price)
        {
            throw new InvalidOperationException("O caixa da construtora não cobre o preço do terreno.");
        }

        market.Buy(state, id, CompanyId.EntityId);
    }

    public void BuyMaterials(SimulationEngine engine, PersonId owner, int quantity)
    {
        var state = Authorize(engine, owner);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        if (quantity > SupplierStock)
        {
            throw new InvalidOperationException("O fornecedor está sem estoque suficiente.");
        }

        var supplier = SettlementAccounts.ForOwner(state, SupplierId.EntityId);
        Pay(state, Treasury(state), supplier, Amount(state, MaterialPrice) * quantity,
            "O caixa da construtora não cobre os materiais.");
        SupplierStock -= quantity;
        Materials += quantity;
    }

    public void StartSite(SimulationEngine engine, PersonId owner, PropertyId id, ConstructionPlan plan)
    {
        var state = Authorize(engine, owner);
        _ = Treasury(state);
        _ = TermsFor(plan);
        var property = RequireLot(state, id);
        bool wantsLot = plan != ConstructionPlan.Renovation;
        if (Site is not null || property.OwnerId != CompanyId.EntityId || (property.Use == PropertyUse.VacantLot) != wantsLot
            || property.Improvements == int.MaxValue)
        {
            throw new InvalidOperationException("Selecione um imóvel próprio compatível com o plano e encerre a obra atual.");
        }

        state.Properties.ReserveForConstruction(id);
        Site = new ConstructionSite(id, plan, Day(engine), 0, EmploymentContractId.None);
    }

    public bool HasCrew(EmploymentState employment) => Site is { } site
        && employment.GetContract(site.Crew) is { IsNone: false, IsActive: true };

    public void HireCrew(SimulationEngine engine, PersonId owner)
    {
        var state = Authorize(engine, owner);
        var site = Site ?? throw new InvalidOperationException("Abra a obra antes de contratar a equipe.");
        if (HasCrew(state.Employment) || state.Employment.GetActiveContractsForPerson(BuilderId).Any())
        {
            throw new InvalidOperationException("A equipe já tem um contrato ativo.");
        }

        if (state.MoneyLedger.GetBalance(Treasury(state)) < Amount(state, DailyWage))
        {
            throw new InvalidOperationException("Reserve pelo menos uma diária no caixa antes de contratar.");
        }

        RequireIdCapacity(engine, 1);
        engine.Commands.Dispatch(new HirePersonCommand { PersonId = BuilderId, JobPositionId = BuilderPositionId, StartDayIndex = Day(engine) });
        Site = site with { Crew = state.Employment.GetActiveContractsForPerson(BuilderId).Single().Id };
    }

    public void ReleaseCrew(SimulationEngine engine, PersonId owner)
    {
        var state = Authorize(engine, owner);
        if (!HasCrew(state.Employment))
        {
            throw new InvalidOperationException("A obra está sem equipe ativa.");
        }

        state.Employment.TerminateContract(Site!.Crew, Day(engine));
    }

    public void CancelSite(SimulationEngine engine, PersonId owner)
    {
        var state = Authorize(engine, owner);
        var site = Site ?? throw new InvalidOperationException("Não há obra em andamento.");
        if (HasCrew(state.Employment))
        {
            state.Employment.TerminateContract(site.Crew, Day(engine));
        }

        state.Properties.ReleaseConstruction(site.PropertyId);
        Site = null;
    }

    public static Money SaleOffer(ResidentialProperty property, CurrencyCode currency)
    {
        long basePrice = property.Use == PropertyUse.Commercial ? 39000 : 28000;
        return new Money(basePrice + Math.Max(0, property.Improvements - 1) * 8000L, currency);
    }

    public Money Sell(SimulationEngine engine, PersonId owner, PropertyId id)
    {
        var state = Authorize(engine, owner);
        var property = RequireCompleted(state, id);
        var market = state.RealEstateMarket!;
        var price = SaleOffer(property, state.MoneyLedger.Currency);
        var buyer = property.Use == PropertyUse.Commercial ? SupplierId : HouseBuyerId;
        var payer = SettlementAccounts.ForOwner(state, buyer.EntityId);
        if (state.MoneyLedger.GetBalance(payer) < price)
        {
            throw new InvalidOperationException("O comprador está sem caixa para fechar a venda.");
        }

        market.ListForSale(state, id, CompanyId.EntityId, price);
        try
        {
            market.Buy(state, id, buyer.EntityId);
        }
        catch
        {
            market.CancelListing(state, id, CompanyId.EntityId);
            throw;
        }

        return price;
    }

    public void RentHome(SimulationEngine engine, PersonId owner, PropertyId id)
    {
        var state = Authorize(engine, owner);
        var property = RequireCompleted(state, id);
        if (property.Use != PropertyUse.Residential)
        {
            throw new InvalidOperationException("A equipe precisa de um imóvel residencial para alugar.");
        }

        var market = state.RealEstateMarket!;
        var tenant = state.Population.GetPerson(BuilderId).HouseholdId;
        market.ListForRent(state, id, CompanyId.EntityId, Amount(state, DailyRent), 1, RentDays);
        try
        {
            market.SignLease(engine, id, tenant);
        }
        catch
        {
            market.CancelListing(state, id, CompanyId.EntityId);
            throw;
        }
    }

    internal void ProcessDay(SimulationState state, long day)
    {
        bool depot = HasDepot(state.Properties);
        int capacity = depot ? MaxSupplierStock : BasicShelfCapacity;
        int supplied = Math.Min(SupplierReserve, Math.Min(depot ? 3 : 1, Math.Max(0, capacity - SupplierStock)));
        SupplierReserve -= supplied;
        SupplierStock += supplied;

        if (Site is not { } site || !HasCrew(state.Employment))
        {
            return;
        }

        var terms = TermsFor(site.Plan);
        var payroll = state.Employment.GetPayrollState(site.Crew);
        if (Materials < terms.MaterialsPerDay || payroll is not { AccruedUnpaidWagesMinorUnits: 0 } || payroll.NextPayDayIndex - 1 != day)
        {
            return;
        }

        Materials -= terms.MaterialsPerDay;
        int progress = site.Progress + 1;
        if (progress < terms.Days)
        {
            Site = site with { Progress = progress };
            return;
        }

        PropertyUse use = site.Plan switch
        {
            ConstructionPlan.House => PropertyUse.Residential,
            ConstructionPlan.Shop => PropertyUse.Commercial,
            _ => RequireLot(state, site.PropertyId).Use,
        };
        state.Properties.CompleteConstruction(site.PropertyId, use);
        state.Employment.TerminateContract(site.Crew, day);
        Site = null;
    }

    private SimulationState Authorize(SimulationEngine engine, PersonId owner) =>
        ReferenceEquals(engine.State.Construction, this) && owner == OwnerId ? engine.State
            : throw new InvalidOperationException("Somente o proprietário pode administrar a construtora.");

    private ResidentialProperty RequireLot(SimulationState state, PropertyId id) =>
        (id == FirstLotId || id == SecondLotId) && state.Properties.GetProperty(id) is { } property ? property
            : throw new InvalidOperationException("Selecione um dos terrenos do bairro.");

    private ResidentialProperty RequireCompleted(SimulationState state, PropertyId id)
    {
        var property = RequireLot(state, id);
        if (CompanyId.IsNone || property.OwnerId != CompanyId.EntityId || property.Use == PropertyUse.VacantLot || Site?.PropertyId == id)
        {
            throw new InvalidOperationException("A operação exige um imóvel próprio com a obra concluída.");
        }

        return property;
    }

    private AccountId Treasury(SimulationState state) => CompanyId.IsNone
        ? throw new InvalidOperationException("Abra a construtora primeiro.") : SettlementAccounts.ForOwner(state, CompanyId.EntityId);

    private static Money Amount(SimulationState state, long amount) => new(amount, state.MoneyLedger.Currency);
    private static long Day(SimulationEngine engine) => engine.Clock.Current.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds;

    private static void Pay(SimulationState state, AccountId payer, AccountId payee, Money amount, string insufficientFunds)
    {
        if (state.MoneyLedger.GetBalance(payer) < amount)
        {
            throw new InvalidOperationException(insufficientFunds);
        }

        state.MoneyLedger.Transfer(payer, payee, amount);
    }

    private static void RequireIdCapacity(SimulationEngine engine, int count)
    {
        if (engine.EntityIds.NextValue > long.MaxValue - count)
        {
            throw new InvalidOperationException("O mundo atingiu o limite de entidades.");
        }
    }

    internal void Restore(CompanyId company, JobPositionId position, int stock, int reserve, int materials, ConstructionSite? site)
    {
        (CompanyId, BuilderPositionId, SupplierStock, SupplierReserve, Materials, Site) = (company, position, stock, reserve, materials, site);
    }

    internal ConstructionState Clone()
    {
        var clone = new ConstructionState(OwnerId, BuilderId, SupplierId, HouseBuyerId, FirstLotId, SecondLotId);
        clone.Restore(CompanyId, BuilderPositionId, SupplierStock, SupplierReserve, Materials, Site);
        return clone;
    }
}
