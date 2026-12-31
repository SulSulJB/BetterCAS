// BetterCAS - fan-made mod for The Sims 3 by SulSulJB.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// General assembly information
[assembly: AssemblyTitle("BetterCAS")]
[assembly: AssemblyDescription("BetterCAS - a fan-made mod for The Sims 3. Not affiliated with or endorsed by Electronic Arts or Maxis.")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("Jojobou")]
[assembly: AssemblyProduct("BetterCAS")]
[assembly: AssemblyCopyright("Copyright © 2026 Jojobou")]
[assembly: AssemblyTrademark("The Sims is a trademark of Electronic Arts Inc.")]
[assembly: AssemblyCulture("")]

[assembly: ComVisible(false)]
[assembly: Guid("1755f61a-b422-4966-b86b-97e8fa3a1e0e")]

// 0.9 = tester build, 1.0 = public release
[assembly: AssemblyVersion("0.9.0.0")]
[assembly: AssemblyFileVersion("0.9.0.0")]

// Lets the Sims 3 engine load tuning fields (kInstantiator)
// and keep static fields across saves.
[assembly: Sims3.SimIFace.Tunable]
[assembly: Sims3.SimIFace.PersistableStatic]