namespace TorannMagic.AetherFlow
{
    /// <summary>
    /// Public extension point for add-on buildings that connect to an AetherPipeNetwork
    /// and consume pressurized Pure Mana (-1) or dissolved impurities (0..3) directly from pipes.
    /// Lives in TorannMagic.Core so add-ons can depend on Core only; forwarded from TorannMagic.dll
    /// for backward compatibility with existing compiled add-ons.
    /// </summary>
    public interface IAetherPipeConsumer
    {
        bool CanAcceptFromPipe { get; }
        float AcceptFluidFromPipe(int impuritySlot, float offeredPipeUnits);
    }
}
