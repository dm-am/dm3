using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using DM.Domain.Community.Authorization;
using DM.Domain.Community.Features.Icons;
using DM.Domain.Core.Abstractions;
using DM.Domain.Core.Authorization;
using DM.Domain.Core.Exceptions;
using DM.Domain.Core.Users;
using FluentValidation;

namespace DM.Domain.Community.Features.Achievements;

/// <inheritdoc />
internal class AchievementService : IAchievementService
{
    private readonly IIntentionManager _intentionManager;
    private readonly IAchievementRepository _repository;
    private readonly IUserLookupService _userLookup;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<CreateAchievementType> _createTypeValidator;
    private readonly IValidator<UpdateAchievementType> _updateTypeValidator;
    private readonly IValidator<UpdateAchievementCategory> _updateCategoryValidator;

    public AchievementService(
        IIntentionManager intentionManager,
        IAchievementRepository repository,
        IUserLookupService userLookup,
        IDateTimeProvider clock,
        IValidator<CreateAchievementType> createTypeValidator,
        IValidator<UpdateAchievementType> updateTypeValidator,
        IValidator<UpdateAchievementCategory> updateCategoryValidator)
    {
        _intentionManager = intentionManager;
        _repository = repository;
        _userLookup = userLookup;
        _clock = clock;
        _createTypeValidator = createTypeValidator;
        _updateTypeValidator = updateTypeValidator;
        _updateCategoryValidator = updateCategoryValidator;
    }

    /// <inheritdoc />
    public Task<IReadOnlyCollection<AchievementCategory>> GetCategoriesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        // The active catalog is open to everybody: a profile shows it.
        if (includeInactive)
        {
            _intentionManager.ThrowIfForbidden(AchievementIntention.ManageCatalog);
        }

        return _repository.GetCategoriesAsync(includeInactive, ct);
    }

    /// <inheritdoc />
    public async Task<AchievementCategory> UpdateCategoryAsync(UpdateAchievementCategory update, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AchievementIntention.ManageCatalog);

        await _updateCategoryValidator.ValidateAndThrowAsync(update, ct);
        if (update.IconName != null)
        {
            GameIconCatalog.EnsureValid(update.IconName);
        }

        _ = await _repository.GetCategoryAsync(update.Id, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.AchievementCategoryNotFound);
        return await _repository.UpdateCategoryAsync(update, ct);
    }

    /// <inheritdoc />
    public Task<IReadOnlyCollection<AchievementType>> GetTypesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        // The active catalog is open to everybody: a profile shows it.
        if (includeInactive)
        {
            _intentionManager.ThrowIfForbidden(AchievementIntention.ManageCatalog);
        }

        return _repository.GetTypesAsync(includeInactive, ct);
    }

    /// <inheritdoc />
    public async Task<AchievementType> CreateTypeAsync(CreateAchievementType create, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AchievementIntention.ManageCatalog);

        await _createTypeValidator.ValidateAndThrowAsync(create, ct);

        // An unknown category is a 404, not a foreign-key violation.
        _ = await _repository.GetCategoryAsync(create.AchievementCategoryId, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.AchievementCategoryNotFound);

        var existing = await _repository.GetTypeByCodeAsync(create.Code, ct);
        if (existing != null)
        {
            throw new HttpException(HttpStatusCode.Conflict, $"Тир с кодом \"{create.Code}\" уже существует");
        }

        return await _repository.CreateTypeAsync(create, ct);
    }

    /// <inheritdoc />
    public async Task<AchievementType> UpdateTypeAsync(UpdateAchievementType update, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AchievementIntention.ManageCatalog);

        await _updateTypeValidator.ValidateAndThrowAsync(update, ct);
        _ = await _repository.GetTypeAsync(update.Id, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.AchievementTypeNotFound);
        return await _repository.UpdateTypeAsync(update, ct);
    }

    /// <inheritdoc />
    public async Task DeleteTypeAsync(Guid id, CancellationToken ct = default)
    {
        _intentionManager.ThrowIfForbidden(AchievementIntention.ManageCatalog);

        // The repository returns silently when the row is absent.
        _ = await _repository.GetTypeAsync(id, ct)
            ?? throw new HttpException(HttpStatusCode.NotFound, RefusalMessage.AchievementTypeNotFound);
        await _repository.DeleteTypeAsync(id, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<UserAchievement>> GetUserAchievementsAsync(string username, CancellationToken ct = default)
    {
        var user = await _userLookup.GetAsync(username);

        var earned = await _repository.GetUserAchievementsAsync(user.UserId, ct);
        var earnedTypeIds = earned.Select(a => a.Type.Id).ToHashSet();

        var types = await _repository.GetTypesAsync(includeInactive: false, ct);
        var now = _clock.Now;
        var newlyGranted = false;

        foreach (var type in types)
        {
            if (earnedTypeIds.Contains(type.Id))
            {
                continue;
            }

            var value = AchievementMetricResolver.GetValue(type.Category.Metric, user, now);
            if (value < type.Threshold)
            {
                continue;
            }

            // Idempotent: the UNIQUE constraint rejects the duplicate of a concurrent read.
            if (await _repository.TryGrantAsync(user.UserId, type.Id, now, ct))
            {
                newlyGranted = true;
            }
        }

        return newlyGranted
            ? await _repository.GetUserAchievementsAsync(user.UserId, ct)
            : earned;
    }
}
