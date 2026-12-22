namespace AutoTrader.Diagnostics
{
    /// <summary>
    /// Setting defaults that differ between test builds and the public release (MSBuild -p:PublicRelease=true defines
    /// PUBLIC_RELEASE). Engine-free, so both variants are unit-tested.
    /// </summary>
    public static class BuildDefaults
    {
        /// <summary>Default of the "Proof log" setting; a value the player saved in MCM wins.</summary>
#if PUBLIC_RELEASE
        public const bool ProofLog = false;
#else
        public const bool ProofLog = true;
#endif
    }
}
