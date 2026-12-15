using Invigilo.Api.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Invigilo.Api.Retention;

/// <summary>
/// Deletes the camera clips and identity photos of exams that ended more than
/// <see cref="RecordingRetentionOptions.Days"/> ago. They show people's faces and rooms and are needed only until the
/// examiner has reviewed the exam. Attempts, marks and the activity log stay.
/// </summary>
public sealed class RecordingCleaner(
    AppDbContext db,
    IOptions<RecordingRetentionOptions> options,
    TimeProvider clock
)
{
    // A clip is up to a few megabytes: short statements keep locks and the transaction log small.
    private const int BatchSize = 200;

    public async Task<DeletedRecordings> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var days = options.Value.Days;
        if (days == 0)
        {
            return new DeletedRecordings(0, 0);
        }

        var endedBefore = clock.GetUtcNow().UtcDateTime.AddDays(-days);
        var clips = await DeleteInBatchesAsync(
            db.CameraClips.Where(c => c.Attempt.Examination.EndAtUtc < endedBefore).OrderBy(c => c.Id),
            cancellationToken
        );
        var photos = await DeleteInBatchesAsync(
            db.IdentityPhotos.Where(p => p.Attempt.Examination.EndAtUtc < endedBefore).OrderBy(p => p.Id),
            cancellationToken
        );
        return new DeletedRecordings(clips, photos);
    }

    private static async Task<int> DeleteInBatchesAsync<T>(IQueryable<T> expired, CancellationToken cancellationToken)
    {
        var total = 0;
        int deleted;
        do
        {
            deleted = await expired.Take(BatchSize).ExecuteDeleteAsync(cancellationToken);
            total += deleted;
        } while (deleted == BatchSize);
        return total;
    }
}

public sealed record DeletedRecordings(int CameraClips, int IdentityPhotos);
