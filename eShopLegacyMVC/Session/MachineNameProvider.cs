namespace eShopLegacyMVC.Session;

internal sealed class MachineNameProvider : IMachineNameProvider
{
    public string GetMachineName() => Environment.MachineName;
}
