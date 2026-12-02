using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.Time;

namespace CapitalismSim.Simulation.Persistence.Snapshots;

public sealed record MediaBusinessSnapshotDto(long OwnerId, long DeveloperId, long IllustratorId, long DistributorId,
    long LicensorId, long AcquisitionTargetId, long? AcquiredOnDay, long StudioId, long GamePositionId, long ComicPositionId,
    IReadOnlyList<MediaProjectSnapshotDto> Projects);

public sealed record MediaProjectSnapshotDto(long ContractId, string Title, int Format, long StartDay, long? LicenseExpiryDay,
    bool UsesOwnedRights, int PaidDays, int Status, long? ClosedDay);

internal static class MediaBusinessSnapshot
{
    internal static MediaBusinessSnapshotDto Capture(MediaBusiness media) => new(
        media.OwnerId.EntityId.Value, media.DeveloperId.EntityId.Value, media.IllustratorId.EntityId.Value,
        media.DistributorId.EntityId.Value, media.LicensorId.EntityId.Value, media.AcquisitionTargetId.EntityId.Value,
        media.AcquiredOnDay, media.StudioId.EntityId.Value,
        media.GamePositionId.EntityId.Value, media.ComicPositionId.EntityId.Value,
        media.Projects.Select(project => new MediaProjectSnapshotDto(project.ContractId.EntityId.Value,
            project.Title, (int)project.Format, project.StartDay, project.LicenseExpiryDay, project.UsesOwnedRights, project.PaidDays,
            (int)project.Status, project.ClosedDay)).ToArray());

    internal static MediaBusiness? Read(SimulationSnapshotDto snapshot)
    {
        if (snapshot.Media is not { } media)
        {
            return null;
        }

        if (snapshot.Companies is not { } companies || snapshot.Population is not { } population
            || snapshot.Employment is not { } employment || media.Projects is null)
        {
            throw new SnapshotFormatException("A media business requires companies, population and employment.");
        }

        var people = population.Individuals.Select(person => person.PersonId).ToHashSet();
        var companyIds = companies.Companies.Select(company => company.CompanyId).ToHashSet();
        if (!people.Contains(media.OwnerId) || !people.Contains(media.DeveloperId) || !people.Contains(media.IllustratorId)
            || media.OwnerId == media.DeveloperId || media.OwnerId == media.IllustratorId || media.DeveloperId == media.IllustratorId
            || media.DistributorId == media.LicensorId || !companyIds.Contains(media.DistributorId) || !companyIds.Contains(media.LicensorId)
            || !companyIds.Contains(media.AcquisitionTargetId) || media.AcquisitionTargetId == media.DistributorId || media.AcquisitionTargetId == media.LicensorId)
        {
            throw new SnapshotFormatException("The owner, creators and media partners must be distinct existing entities of their type.");
        }

        var business = new MediaBusiness(new PersonId(new EntityId(media.OwnerId)), new PersonId(new EntityId(media.DeveloperId)),
            new PersonId(new EntityId(media.IllustratorId)), new CompanyId(new EntityId(media.DistributorId)),
            new CompanyId(new EntityId(media.LicensorId)), new CompanyId(new EntityId(media.AcquisitionTargetId)));
        if (media.StudioId == 0)
        {
            if (media.GamePositionId != 0 || media.ComicPositionId != 0 || media.Projects.Count != 0 || media.AcquiredOnDay is not null)
            {
                throw new SnapshotFormatException("Studio jobs and projects require a registered studio company.");
            }

            return business;
        }

        if (!companyIds.Contains(media.StudioId) || media.StudioId == media.DistributorId || media.StudioId == media.LicensorId
            || media.StudioId == media.AcquisitionTargetId
            || !HasPosition(companies, media.GamePositionId, media.StudioId, MediaBusiness.DeveloperRole, MediaFormat.Game)
            || !HasPosition(companies, media.ComicPositionId, media.StudioId, MediaBusiness.IllustratorRole, MediaFormat.Comic))
        {
            throw new SnapshotFormatException("The studio company and its two job positions must match the media business.");
        }

        long currentDay = snapshot.Kernel!.CurrentInstantSeconds / SimulationDuration.FromDays(1).TotalSeconds;
        if (media.AcquiredOnDay is { } acquiredOn && (acquiredOn < 0 || acquiredOn > currentDay))
        {
            throw new SnapshotFormatException("The media acquisition date is outside the world clock.");
        }

        var contracts = employment.Contracts.ToDictionary(contract => contract.EmploymentContractId);
        var projects = new List<MediaProject>(media.Projects.Count);
        long lastId = 0;
        long? lastClosedDay = 0;
        foreach (var project in media.Projects)
        {
            if (project is null || lastClosedDay is null || project.StartDay < lastClosedDay || project.StartDay > currentDay
                || project.ContractId <= lastId || string.IsNullOrWhiteSpace(project.Title) || project.Title.Length > MediaBusiness.MaxTitleLength
                || project.Format is not ((int)MediaFormat.Game) and not ((int)MediaFormat.Comic)
                || (project.LicenseExpiryDay is { } expiry && expiry != project.StartDay + MediaBusiness.LicenseDays)
                || (project.UsesOwnedRights && (project.LicenseExpiryDay is not null || project.Format != (int)MediaFormat.Comic
                    || media.AcquiredOnDay is not { } acquisition || project.StartDay < acquisition))
                || !contracts.TryGetValue(project.ContractId, out var contract))
            {
                throw new SnapshotFormatException("The studio project history has invalid dates, titles or references.");
            }

            var format = (MediaFormat)project.Format;
            int requiredDays = MediaBusiness.TermsFor(format).Days;
            var expected = format == MediaFormat.Game ? (media.DeveloperId, media.GamePositionId) : (media.IllustratorId, media.ComicPositionId);
            if ((contract.PersonId, contract.JobPositionId) != expected || contract.CompanyId != media.StudioId
                || contract.StartDayIndex != project.StartDay || (project.PaidDays < 0 || project.PaidDays > requiredDays)
                || project.PaidDays > currentDay - project.StartDay || contract.PayIntervalDays != 1
                || contract.PayAmountMinorUnits != MediaBusiness.TermsFor(format).DailyWage
                || (contract.EndDayIndex != -1 && (contract.EndDayIndex < project.StartDay + project.PaidDays || contract.EndDayIndex > currentDay)))
            {
                throw new SnapshotFormatException("The studio project does not match its employment contract.");
            }

            var status = (MediaProjectStatus)project.Status;
            bool closed = project.ClosedDay is { } end && end >= contract.EndDayIndex && end <= currentDay && contract.EndDayIndex >= project.StartDay;
            bool valid = status switch
            {
                MediaProjectStatus.InProduction => project.PaidDays < requiredDays && project.ClosedDay is null,
                MediaProjectStatus.Ready => project.PaidDays == requiredDays && project.ClosedDay is null && contract.EndDayIndex != -1,
                MediaProjectStatus.Released => project.PaidDays == requiredDays && closed
                    && (project.LicenseExpiryDay is null || project.ClosedDay < project.LicenseExpiryDay),
                MediaProjectStatus.Canceled => closed,
                _ => false,
            };
            if (!valid)
            {
                throw new SnapshotFormatException("The studio project status disagrees with progress, license or closure.");
            }

            projects.Add(new MediaProject(new EmploymentContractId(new EntityId(project.ContractId)), project.Title, format,
                project.StartDay, project.LicenseExpiryDay, project.UsesOwnedRights, project.PaidDays, status, project.ClosedDay));
            (lastId, lastClosedDay) = (project.ContractId, project.ClosedDay);
        }

        business.Restore(new CompanyId(new EntityId(media.StudioId)), new JobPositionId(new EntityId(media.GamePositionId)),
            new JobPositionId(new EntityId(media.ComicPositionId)), media.AcquiredOnDay, projects);
        return business;
    }

    private static bool HasPosition(CompaniesSnapshotDto companies, long positionId, long studioId, JobRoleCode role, MediaFormat format) =>
        companies.JobPositions.Any(position => position.JobPositionId == positionId && position.CompanyId == studioId
            && position.JobRoleCode == role.Value && position.PayIntervalDays == 1
            && position.PayAmountMinorUnits == MediaBusiness.TermsFor(format).DailyWage);
}
