namespace GHLearning.CQRSSample.SharedKernel;

public interface ISequentialGuidGenerator
{
	Task<Guid> NewIdAsync(CancellationToken cancellationToken = default);
}
