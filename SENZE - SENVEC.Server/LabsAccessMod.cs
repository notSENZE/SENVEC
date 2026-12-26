using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Senvec.Server;

[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.PostLoad + 2_000)]
public sealed class LabsAccessMod(LocationTable locations) : IOnLoad
{
    private const string AccessCardTemplateId = "6b074f53de080e6e821a6643";

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var labs = locations.Laboratory.Base;
        labs.AccessKeys = (labs.AccessKeys ?? Array.Empty<string>())
            .Append(AccessCardTemplateId).Distinct().ToArray();
        labs.AccessKeysPvE = (labs.AccessKeysPvE ?? Array.Empty<string>())
            .Append(AccessCardTemplateId).Distinct().ToArray();

        return Task.CompletedTask;
    }
}
