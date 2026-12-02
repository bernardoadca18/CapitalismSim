using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Properties;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Persistence.Snapshots;

public sealed record ConstructionSnapshotDto(long OwnerId, long BuilderId, long SupplierId, long HouseBuyerId,
    long FirstLotId, long SecondLotId, long CompanyId, long BuilderPositionId, int SupplierStock, int SupplierReserve,
    int Materials, ConstructionSiteSnapshotDto? Site);

public sealed record ConstructionSiteSnapshotDto(long PropertyId, int Plan, long StartedDay, int Progress, long CrewContractId);

internal static class ConstructionSnapshot
{
    internal static ConstructionSnapshotDto Capture(ConstructionState construction) => new(
        construction.OwnerId.EntityId.Value, construction.BuilderId.EntityId.Value, construction.SupplierId.EntityId.Value,
        construction.HouseBuyerId.EntityId.Value, construction.FirstLotId.EntityId.Value, construction.SecondLotId.EntityId.Value,
        construction.CompanyId.EntityId.Value, construction.BuilderPositionId.EntityId.Value,
        construction.SupplierStock, construction.SupplierReserve, construction.Materials,
        construction.Site is { } site ? new ConstructionSiteSnapshotDto(site.PropertyId.EntityId.Value, (int)site.Plan,
            site.StartedDay, site.Progress, site.Crew.EntityId.Value) : null);

    internal static ConstructionState? Read(SimulationSnapshotDto snapshot, PropertiesState properties)
    {
        if (snapshot.Construction is not { } data)
        {
            return null;
        }

        int available = ConstructionState.TotalMaterials;
        if (data.FirstLotId <= 0 || data.SecondLotId <= 0)
        {
            throw new SnapshotFormatException("Construction lots must have valid property IDs.");
        }

        var first = new PropertyId(new EntityId(data.FirstLotId));
        var second = new PropertyId(new EntityId(data.SecondLotId));
        if (snapshot.Population is not { } population || snapshot.Companies is not { } companies
            || snapshot.Employment is not { } employment || snapshot.RealEstateMarket is null
            || data.OwnerId == data.BuilderId || data.SupplierId == data.HouseBuyerId || first == second
            || properties.GetProperty(first) is null || properties.GetProperty(second) is null
            || !population.Individuals.Any(person => person.PersonId == data.OwnerId)
            || !population.Individuals.Any(person => person.PersonId == data.BuilderId)
            || !companies.Companies.Any(company => company.CompanyId == data.SupplierId)
            || !companies.Companies.Any(company => company.CompanyId == data.HouseBuyerId)
            || data.SupplierStock is < 0 or > ConstructionState.MaxSupplierStock || data.SupplierReserve < 0 || data.Materials < 0
            || (long)data.SupplierStock + data.SupplierReserve + data.Materials > available)
        {
            throw new SnapshotFormatException("Construction needs valid participants, lots and conserved materials.");
        }

        var construction = new ConstructionState(new PersonId(new EntityId(data.OwnerId)), new PersonId(new EntityId(data.BuilderId)),
            new CompanyId(new EntityId(data.SupplierId)), new CompanyId(new EntityId(data.HouseBuyerId)), first, second);
        if (data.CompanyId == 0)
        {
            if (data.BuilderPositionId != 0 || data.Materials != 0 || data.Site is not null || data.SupplierReserve + data.SupplierStock != available)
            {
                throw new SnapshotFormatException("An unregistered developer cannot own materials or a job site.");
            }
        }
        else if (data.CompanyId == data.SupplierId || data.CompanyId == data.HouseBuyerId
            || !companies.Companies.Any(company => company.CompanyId == data.CompanyId)
            || !companies.JobPositions.Any(position => position.JobPositionId == data.BuilderPositionId && position.CompanyId == data.CompanyId
                && position.JobRoleCode == ConstructionState.BuilderRole.Value && position.PayIntervalDays == 1
                && position.PayAmountMinorUnits == ConstructionState.DailyWage))
        {
            throw new SnapshotFormatException("The construction company does not own a matching crew position.");
        }

        ConstructionSite? site = null;
        if (data.Site is { } entry)
        {
            if (entry.PropertyId <= 0)
            {
                throw new SnapshotFormatException("The site needs a valid property ID.");
            }

            var id = new PropertyId(new EntityId(entry.PropertyId));
            var plan = (ConstructionPlan)entry.Plan;
            long day = snapshot.Kernel.CurrentInstantSeconds / SimulationDuration.FromDays(1).TotalSeconds;
            if ((id != first && id != second) || properties.GetProperty(id) is not { } property
                || property.OwnerId.Value != data.CompanyId || property.Improvements == int.MaxValue || !Enum.IsDefined(plan)
                || (property.Use == PropertyUse.VacantLot) != (plan != ConstructionPlan.Renovation)
                || entry.StartedDay < 0 || entry.StartedDay > day)
            {
                throw new SnapshotFormatException("The construction plan is incompatible with its site.");
            }

            var terms = ConstructionState.TermsFor(plan);
            int used = available - data.SupplierReserve - data.SupplierStock - data.Materials;
            var contract = employment.Contracts.FirstOrDefault(c => c.EmploymentContractId == entry.CrewContractId);
            if (entry.Progress < 0 || entry.Progress >= terms.Days || entry.Progress > day - entry.StartedDay
                || entry.Progress * terms.MaterialsPerDay > used || (entry.CrewContractId == 0 && entry.Progress > 0)
                || (entry.CrewContractId != 0 && (contract is null || contract.PersonId != data.BuilderId
                    || contract.CompanyId != data.CompanyId || contract.JobPositionId != data.BuilderPositionId
                    || contract.PayAmountMinorUnits != ConstructionState.DailyWage || contract.PayIntervalDays != 1
                    || contract.StartDayIndex < entry.StartedDay || contract.StartDayIndex > day || contract.EndDayIndex > day)))
            {
                throw new SnapshotFormatException("The construction progress does not match the materials or crew contract.");
            }

            try
            {
                properties.ReserveForConstruction(id);
            }
            catch (InvalidOperationException ex)
            {
                throw new SnapshotFormatException($"The site conflicts with another use of the property: {ex.Message}");
            }

            site = new ConstructionSite(id, plan, entry.StartedDay, entry.Progress,
                new EmploymentContractId(new EntityId(entry.CrewContractId)));
        }

        construction.Restore(new CompanyId(new EntityId(data.CompanyId)), new JobPositionId(new EntityId(data.BuilderPositionId)),
            data.SupplierStock, data.SupplierReserve, data.Materials, site);
        return construction;
    }
}
