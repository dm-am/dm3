using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using DM.Domain.Community.Authorization;
using DM.Domain.Community.Features.Icons;
using DM.Domain.Core.Authorization;
using DM.Domain.Core.Enums;
using DM.Domain.Core.Events;
using DM.Domain.Core.Exceptions;
using DM.Domain.Core.Identity;
using DM.Domain.Core.Users;
using FluentValidation;

namespace DM.Domain.Community.Features.Awards;

/// <inheritdoc />
internal class AwardService : IAwardService
{
    private readonly IIntentionManager _intentionManager;
    private readonly IAwardRepository _repository;
    private readonly IUserLookupService _userLookup;
    private readonly IIdentityProvider _identity;
    private readonly IEventProducer _eventProducer;
    private readonly IValidator<CreateAwardType> _createTypeValidator;
    private readonly IValidator<UpdateAwardType> _updateTypeValidator;
    private readonly IValidator<CreateContestSeries> _createSeriesValidator;
    private readonly IValidator<UpdateContestSeries> _updateSeriesValidator;

    public AwardService(
        IIntentionManager intentionManager,
        IAwardRepository repository,
        IUserLookupService userLookup,
        IIdentityProvider identity,
        IEventProducer eventProducer,
        IValidator<CreateAwardType> createTypeValidator,
        IValidator<UpdateAwardType> updateTypeValidator,
        IValidator<CreateContestSeries> createSeriesValidator,
        IValidator<UpdateContestSeries> updateSeriesValidator)
    {
        _intentionManager = intentionManager;
        _repository = repository;
        _userLookup = userLookup;
        _identity = identity;
        _eventProducer = eventProducer;
        _createTypeValidator = createTypeValidator;
        _updateTypeValidator = updateTypeValidator;
        _createSeriesValidator = createSeriesValidator;
        _updateSeriesValidator = updateSeriesValidator;
    }

    public Task<IReadOnlyCollection<AwardType>> GetTypesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        // The active catalog is open to everybody: a profile shows it.
        if (includeInactive)
        {
            _intentionManager.ThrowIfForbidden(AwardIntention.ManageCatalog);
        }

        return _repository.GetTypesAsync(includeInactive, ct);
    }

    public async Task<AwardType> CreateTypeAsync(CreateAwardType create, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AwardIntention.ManageCatalog);

        await _createTypeValidator.ValidateAndThrowAsync(create, ct);
        GameIconCatalog.EnsureValid(create.IconName);
        var existing = await _repository.GetTypeByCodeAsync(create.Code, ct);
        if (existing != null)
        {
            throw new HttpException(HttpStatusCode.Conflict, $"Тип награды с кодом \"{create.Code}\" уже существует");
        }
        return await _repository.CreateTypeAsync(create, ct);
    }

    public async Task<AwardType> UpdateTypeAsync(UpdateAwardType update, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AwardIntention.ManageCatalog);

        await _updateTypeValidator.ValidateAndThrowAsync(update, ct);
        if (update.IconName != null)
        {
            GameIconCatalog.EnsureValid(update.IconName);
        }

        _ = await _repository.GetTypeAsync(update.Id, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.AwardTypeNotFound);
        return await _repository.UpdateTypeAsync(update, ct);
    }

    public async Task DeactivateTypeAsync(Guid id, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AwardIntention.ManageCatalog);

        _ = await _repository.GetTypeAsync(id, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.AwardTypeNotFound);
        await _repository.UpdateTypeAsync(new UpdateAwardType { Id = id, IsActive = false }, ct);
    }

    public Task<IReadOnlyCollection<ContestSeries>> GetSeriesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        // The active series are open to everybody: a profile shows them.
        if (includeInactive)
        {
            _intentionManager.ThrowIfForbidden(AwardIntention.ManageCatalog);
        }

        return _repository.GetSeriesAsync(includeInactive, ct);
    }

    public async Task<ContestSeries> CreateSeriesAsync(CreateContestSeries create, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AwardIntention.ManageCatalog);

        await _createSeriesValidator.ValidateAndThrowAsync(create, ct);

        // (ContestType, Number) is unique in the schema: a 409 here, not a DbUpdateException.
        var series = await _repository.GetSeriesAsync(includeInactive: true, ct);
        if (series.Any(s => s.ContestType == create.ContestType && s.Number == create.Number))
        {
            throw new HttpException(HttpStatusCode.Conflict,
                $"Серия конкурсов {create.Number} этого типа уже существует");
        }

        return await _repository.CreateSeriesAsync(create, ct);
    }

    public async Task<ContestSeries> UpdateSeriesAsync(UpdateContestSeries update, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AwardIntention.ManageCatalog);

        await _updateSeriesValidator.ValidateAndThrowAsync(update, ct);
        _ = await _repository.GetSeriesAsync(update.Id, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.ContestSeriesNotFound);
        return await _repository.UpdateSeriesAsync(update, ct);
    }

    public async Task DeactivateSeriesAsync(Guid id, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AwardIntention.ManageCatalog);

        _ = await _repository.GetSeriesAsync(id, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.ContestSeriesNotFound);
        await _repository.UpdateSeriesAsync(new UpdateContestSeries { Id = id, IsActive = false }, ct);
    }

    public async Task<IReadOnlyCollection<UserAward>> GetUserAwardsAsync(string username, CancellationToken ct = default)
    {
        var user = await _userLookup.GetAsync(username);
        return await _repository.GetUserAwardsAsync(user.UserId, ct);
    }

    public async Task<IReadOnlyCollection<UserAward>> GetSeriesAwardsAsync(Guid seriesId, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AwardIntention.ManageCatalog);

        _ = await _repository.GetSeriesAsync(seriesId, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.ContestSeriesNotFound);
        return await _repository.GetSeriesAwardsAsync(seriesId, ct);
    }

    public async Task<UserAward> GrantAsync(string username, Guid awardTypeId, Guid? contestSeriesId, string? workUrl, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AwardIntention.Grant);

        var user = await _userLookup.GetAsync(username);

        var type = await _repository.GetTypeAsync(awardTypeId, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.AwardTypeNotFound);
        if (!type.IsActive)
        {
            throw new HttpException(HttpStatusCode.BadRequest, "Нельзя выдать награду неактивного типа");
        }

        if (contestSeriesId.HasValue)
        {
            var series = await _repository.GetSeriesAsync(contestSeriesId.Value, ct)
                ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.ContestSeriesNotFound);
            if (!series.IsActive)
            {
                throw new HttpException(HttpStatusCode.BadRequest, "Нельзя выдать награду в неактивной серии конкурсов");
            }
        }

        var create = new CreateUserAward
        {
            UserId = user.UserId,
            AwardTypeId = awardTypeId,
            ContestSeriesId = contestSeriesId,
            WorkUrl = string.IsNullOrWhiteSpace(workUrl) ? null : workUrl.Trim(),
        };
        var granted = await _repository.CreateAsync(create, _identity.Current.User.UserId, ct);

        // The worker turns the event into the recipient's notification.
        await _eventProducer.SendAsync(EventType.AwardGranted, granted.Id);

        return granted;
    }

    public async Task RevokeAsync(Guid awardId, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AwardIntention.Grant);

        _ = await _repository.GetAsync(awardId, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.AwardNotFound);

        await _repository.RevokeAsync(awardId, _identity.Current.User.UserId, ct);
    }
}
