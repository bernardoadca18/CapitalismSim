using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Employment;
using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Finance;
using CapitalismSim.Simulation.Core.Properties;
using CapitalismSim.Simulation.Core.Time;
using CapitalismSim.Simulation.Persistence.Snapshots;

namespace CapitalismSim.Game;

internal sealed class FirstShiftSession
{
    private readonly SimulationSession _simulation = new();
    private PersonId _person;
    private HouseholdId _household;
    private JobPositionId _shiftPosition;
    private SimulationEngine Engine => _simulation.Engine ?? throw new InvalidOperationException("Abra uma partida primeiro.");

    public bool IsOpen => _simulation.Engine is not null;
    public long Day => Engine.Clock.Current.TotalSeconds / SimulationDuration.FromDays(1).TotalSeconds;
    public Money Balance => Engine.State.MoneyLedger.GetBalance(Engine.State.Population.GetPerson(_person).PersonalAccountId);
    public Money Price => Engine.State.BasicEconomy!.UnitPrice;
    public long Stock => Engine.State.BasicEconomy!.AvailableStock;
    public ProvisionBalance Pantry => Engine.State.Provisions!.GetBalance(_household)!;
    public bool HasProfessions => Engine.State.Professions is not null;
    public long WarehouseStock => Engine.State.BasicEconomy!.UnitsAwaitingDelivery - Cargo;
    public long RemainingInputs => Engine.State.BasicEconomy!.RemainingInputs;
    public bool OnShift => FindShift() is not null;
    public Profession? ActiveProfession => FindShift() is { } shift
        ? (Engine.State.Professions?.GetProfession(shift.JobPositionId) ?? Profession.Warehouse) : null;
    public WorkStage? Stage => Engine.State.Professions?.GetProgress(Engine.State.Employment)?.Stage;
    public int Cargo => Engine.State.Professions?.GetProgress(Engine.State.Employment)?.CargoUnits ?? 0;
    public MediaBusiness? Media => Engine.State.Media;
    public SecuritiesMarket? Securities => Engine.State.Securities;
    public string? EquityIssuer => Securities is { } market ? Engine.State.Companies.GetCompany(market.Issuer)?.Name : null;
    public long PoolReceipts => Securities is { } market ? Engine.State.MoneyLedger.GetBalance(market.PoolAccount).MinorUnits : 0;
    public long PoolArrears => Securities?.PoolArrears(Engine.State) ?? 0;
    public SecurityQuote Quote(SecurityKind kind) => Securities!.Quote(Engine.State, kind);
    public void Trade(SecurityKind kind, bool buy) => Securities!.Trade(Engine.State, _person, kind, 1, buy);
    public void ProtectJunior() => Securities!.BuyProtection(Engine.State, _person);
    public ConstructionState? Construction => Engine.State.Construction;
    public string? ContractorName => Construction is { } construction ? Engine.State.Companies.GetCompany(construction.CompanyId)?.Name : null;
    public Money ConstructionBalance => Construction is { } construction && Engine.State.Companies.GetCompany(construction.CompanyId) is { } company
        ? Engine.State.MoneyLedger.GetBalance(company.TreasuryAccountId) : Money.Zero(Balance.Currency);
    public bool ConstructionCrew => Construction?.HasCrew(Engine.State.Employment) == true;
    public long ConstructionWageArrears => Construction?.Site is { } site
        ? Engine.State.Employment.GetPayrollState(site.Crew)?.AccruedUnpaidWagesMinorUnits ?? 0 : 0;
    public bool SupplierDepot => Construction?.HasDepot(Engine.State.Properties) == true;
    public string? StudioName => Media is { } media ? Engine.State.Companies.GetCompany(media.StudioId)?.Name : null;
    public string? AcquisitionTargetName => Media is { } media ? Engine.State.Companies.GetCompany(media.AcquisitionTargetId)?.Name : null;
    public Money StudioBalance => Media is { } media && Engine.State.Companies.GetCompany(media.StudioId) is { } studio
        ? Engine.State.MoneyLedger.GetBalance(studio.TreasuryAccountId) : Money.Zero(Balance.Currency);
    public void SaveCopy(string path) => _simulation.SaveCopy(path);

    public void Open(string path)
    {
        (PersonId Person, HouseholdId Household, JobPositionId Position) avatar = default;
        _simulation.Open(path, engine => avatar = SelectAvatar(engine));
        (_person, _household, _shiftPosition) = avatar;
    }

    private static (PersonId, HouseholdId, JobPositionId) SelectAvatar(SimulationEngine engine)
    {
        var state = engine.State;
        var households = state.Provisions?.GetBalances().ToArray();
        if (households is not { Length: 1 } || state.BasicEconomy is null)
        {
            throw new SnapshotFormatException("Abra um save do Primeiro Turno para jogar nesta cena.");
        }

        var household = state.Population.GetHousehold(households[0].HouseholdId)!;
        if (household.MemberCount != 1)
        {
            throw new SnapshotFormatException("O Primeiro Turno precisa de uma moradia com um único morador jogável.");
        }

        PersonId person = household.Members.Single();
        if (state.Securities is { } securities && securities.Investor != person)
        {
            throw new SnapshotFormatException("O investidor da corretora deve ser o personagem jogável.");
        }

        if (state.Construction is { } construction && construction.OwnerId != person)
        {
            throw new SnapshotFormatException("O proprietário da construtora deve ser o personagem jogável.");
        }

        if (state.Media is { } media && media.OwnerId != person)
        {
            throw new SnapshotFormatException("O proprietário do estúdio deve ser o personagem jogável.");
        }

        if (state.Professions is { } work)
        {
            if (work.WorkerId != person)
            {
                throw new SnapshotFormatException("O morador do save não corresponde às profissões jogáveis.");
            }

            return (person, household.Id, work.WarehouseId);
        }

        var positions = state.Companies.GetAllPositionIds().Where(id =>
        {
            var position = state.Companies.GetPosition(id);
            return position.CompanyId == state.BasicEconomy.SellerId && position.Compensation.PayIntervalDays == 1;
        }).ToArray();
        if (positions.Length != 1)
        {
            throw new SnapshotFormatException("O Primeiro Turno precisa de um morador e uma vaga com pagamento diário.");
        }

        return (person, household.Id, positions[0]);
    }

    private JobPositionId PositionFor(Profession profession) => profession == Profession.Warehouse ? _shiftPosition
        : (Engine.State.Professions?.CourierId ?? throw new InvalidOperationException("Este save ainda tem apenas a vaga do armazém."));

    public Money GetWage(Profession profession) => Engine.State.Companies.GetPosition(PositionFor(profession)).Compensation.PayAmount;

    public void AcceptShift(Profession profession = Profession.Warehouse)
    {
        if (OnShift)
        {
            throw new InvalidOperationException("Você já tem um turno em andamento.");
        }

        if (profession == Profession.Courier && HasProfessions && WarehouseStock == 0)
        {
            throw new InvalidOperationException("A expedição está vazia. Faça um turno no armazém para preparar um lote.");
        }

        if (profession == Profession.Warehouse && HasProfessions && RemainingInputs == 0)
        {
            throw new InvalidOperationException("O armazém está sem insumos.");
        }

        Engine.Commands.Dispatch(new HirePersonCommand
        {
            PersonId = _person,
            JobPositionId = PositionFor(profession),
            StartDayIndex = Day,
        });
    }

    public void Collect()
    {
        var contract = FindShift() ?? throw new InvalidOperationException("Aceite a vaga no mural antes de trabalhar.");
        Engine.State.Professions!.Collect(Engine.State, contract.Id);
    }

    public (Money Paid, Money Promised, int Units) CompleteShift(Profession profession = Profession.Warehouse)
    {
        var contract = FindShift() ?? throw new InvalidOperationException("Aceite a vaga no mural antes de trabalhar.");
        if (contract.JobPositionId != PositionFor(profession))
        {
            throw new InvalidOperationException("Conclua as tarefas da sua vaga atual.");
        }

        var payroll = Engine.State.Employment.GetPayrollState(contract.Id)!;
        if (payroll.NextPayDayIndex != checked(Day + 1))
        {
            throw new InvalidOperationException("A data de pagamento deste turno está fora do calendário da partida.");
        }

        int units = 0;
        if (Engine.State.Professions is { } work && Stage != WorkStage.ReadyForPayroll)
        {
            units = work.Finish(Engine.State, contract.Id);
        }

        long priorArrears = payroll.AccruedUnpaidWagesMinorUnits;
        _simulation.Advance(1);
        var promised = new Money(contract.PayAmountMinorUnits, Balance.Currency);
        var paid = new Money(checked(priorArrears + contract.PayAmountMinorUnits - payroll.AccruedUnpaidWagesMinorUnits), Balance.Currency);
        if (!HasProfessions)
        {
            _simulation.EndEmployment(contract.Id);
        }

        return (paid, promised, units);
    }

    public void CancelShift()
    {
        var contract = FindShift() ?? throw new InvalidOperationException("Você não tem um turno em andamento.");
        _simulation.EndEmployment(contract.Id);
    }

    public bool BuyProvision() => Engine.State.Provisions!.TryPurchase(Engine.State, _person);

    public void FoundStudio(string name) => Media!.Found(Engine, _person, name);
    public void InvestInStudio() => Media!.Invest(Engine, _person);
    public void AcquireStudio() => Media!.Acquire(Engine, _person);
    public void StartProject(string title, MediaFormat format, bool adapt) => Media!.Start(Engine, _person, title, format, adapt);
    public (Money Gross, Money Royalty) ReleaseProject() => Media!.Release(Engine, _person);
    public void CancelProject() => Media!.Cancel(Engine, _person);

    public ResidentialProperty GetLot(bool second) => Engine.State.Properties.GetProperty(second ? Construction!.SecondLotId : Construction!.FirstLotId)!;
    public PropertyListing? GetListing(PropertyId id) => Engine.State.RealEstateMarket?.GetListings().FirstOrDefault(listing => listing.PropertyId == id);
    public RentalAgreement? GetActiveLease(PropertyId id) => Engine.State.RealEstateMarket?.GetLeases().FirstOrDefault(lease => lease.PropertyId == id && lease.IsActive);
    public void FoundConstruction(string name) => Construction!.Found(Engine, _person, name);
    public void InvestInConstruction() => Construction!.Invest(Engine, _person);
    public void BuyLot(PropertyId id) => Construction!.BuyLot(Engine, _person, id);
    public void BuyMaterials(int count) => Construction!.BuyMaterials(Engine, _person, count);
    public void OpenSite(PropertyId id, ConstructionPlan plan) => Construction!.StartSite(Engine, _person, id, plan);
    public void HireBuilder() => Construction!.HireCrew(Engine, _person);
    public void ReleaseBuilder() => Construction!.ReleaseCrew(Engine, _person);
    public void CancelSite() => Construction!.CancelSite(Engine, _person);
    public Money SellBuilding(PropertyId id) => Construction!.Sell(Engine, _person, id);
    public void RentBuilding(PropertyId id) => Construction!.RentHome(Engine, _person, id);

    public void Rest()
    {
        if (OnShift)
        {
            throw new InvalidOperationException("Conclua o turno ou encerre-o pelo menu antes de descansar.");
        }

        _simulation.Advance(1);
    }

    private EmploymentContract? FindShift() => Engine.State.Employment.GetActiveContractsForPerson(_person)
        .Where(contract => contract.JobPositionId == _shiftPosition || Engine.State.Professions?.CourierId == contract.JobPositionId)
        .OrderBy(contract => contract.Id.EntityId.Value)
        .Select(contract => (EmploymentContract?)contract)
        .FirstOrDefault();
}
