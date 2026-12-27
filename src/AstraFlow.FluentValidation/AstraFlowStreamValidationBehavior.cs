using System.Runtime.CompilerServices;
using AstraFlow.Mediator;
using FluentValidation;
using Microsoft.Extensions.Options;

namespace AstraFlow.FluentValidation;

internal sealed class AstraFlowStreamValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators,
    IOptions<AstraFlowValidationOptions> options) : IStreamPipelineBehavior<TRequest, TResponse>
    where TRequest : IStreamRequest<TResponse>
{
    private readonly IValidator<TRequest>[] validatorsForRequest = validators.ToArray();

    public async IAsyncEnumerable<TResponse> Handle(
        TRequest request,
        StreamHandlerDelegate<TResponse> next,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var errors = await AstraFlowValidationBehavior<TRequest, TResponse>.Validate(
            request, validatorsForRequest, options.Value, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        if (errors.Count != 0)
            throw new AstraFlowValidationException(errors);

        await foreach (var item in next().WithCancellation(cancellationToken))
            yield return item;
    }
}
