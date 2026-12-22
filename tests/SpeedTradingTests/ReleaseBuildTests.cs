using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using AutoTrader.Diagnostics;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>What a released build must hold: the module manifest and the build-dependent setting defaults.</summary>
    public class ReleaseBuildTests
    {
        [Fact]
        public void ModuleVersion_MatchesModVersion_AndIsAtLeastTwo()
        {
            string version = (string)Manifest().Root.Element("Version").Attribute("value");
            XDocument project = XDocument.Load(SourceFile("AutoTrader.csproj"));
            string modVersion = project.Descendants().Single(e => e.Name.LocalName == "ModVersion").Value;

            Assert.Equal("v" + modVersion, version);
            // Above the former "v1.5.7", so a save never sees the module version go down.
            Assert.True(System.Version.Parse(modVersion).Major >= 2);
        }

        [Theory]
        [InlineData("Native")]
        [InlineData("SandBoxCore")]
        [InlineData("Sandbox")]
        public void ModuleManifest_DependsOn(string id)
        {
            Assert.Contains(id, Manifest().Descendants("DependedModule").Select(e => (string)e.Attribute("Id")));
        }

        // The four the store page names as needed: the launcher only warns about what the manifest requires.
        [Theory]
        [InlineData("Bannerlord.Harmony")]
        [InlineData("Bannerlord.ButterLib")]
        [InlineData("Bannerlord.UIExtenderEx")]
        [InlineData("Bannerlord.MBOptionScreen")]
        public void ModuleManifest_Requires(string id)
        {
            XElement entry = Manifest().Descendants("DependedModule").SingleOrDefault(e => (string)e.Attribute("Id") == id);

            Assert.NotNull(entry);
            Assert.Equal("false", (string)entry.Attribute("Optional"));
        }

        [Fact]
        public void ProofLogDefault_IsOffOnlyInThePublicRelease()
        {
#if PUBLIC_RELEASE
            Assert.False(BuildDefaults.ProofLog);
#else
            Assert.True(BuildDefaults.ProofLog);
#endif
        }

        private static XDocument Manifest()
        {
            return XDocument.Load(SourceFile("SubModule.xml"));
        }

        private static string SourceFile(string name)
        {
            string dir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                string candidate = Path.Combine(dir, "AutoTrader", "src", name);
                if (File.Exists(candidate))
                    return candidate;
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
            Assert.Fail("AutoTrader/src/" + name + " not found above " + AppContext.BaseDirectory);
            return null;
        }
    }
}
