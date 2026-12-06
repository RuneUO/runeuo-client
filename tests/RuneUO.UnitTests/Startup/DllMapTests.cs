// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace RuneUO.UnitTests.Startup;

public class DllMapTests
{
    [Fact]
    public void ManagedUnixStartupKeepsFnasNativeLibraryResolver()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
            return;

        // Like the client build, the test output must carry FNA's mapping file.
        // Without it FNA does not install a resolver, so this test would pass
        // without exercising the duplicate-registration failure.
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "FNA.dll.config")));

        RuntimeHelpers.RunModuleConstructor(typeof(ColorWriteChannels).Module.ModuleHandle);

        DllMap.Init();
    }
}
