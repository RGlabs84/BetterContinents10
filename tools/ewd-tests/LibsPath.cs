// Added by Wubarrk on 2026-12-06 so that the suite runs on a machine that is not the Linux box (0.11.2).
// SPDX-License-Identifier: MIT

using System;
using System.IO;

namespace EwdTest;

// Where libs-Tools is: the environment variable BC_LIBS_TOOLS, else the folder beside this repository (the csproj's own ../libs-Tools: found by walking up from the program's
// folder to the one that holds BetterContinents.csproj), else the Linux box's path, as before.
internal static class LibsPath
{
  internal static readonly string Root = Find();

  private static string Find()
  {
    var env = Environment.GetEnvironmentVariable("BC_LIBS_TOOLS");
    if (!string.IsNullOrEmpty(env) && Directory.Exists(env))
      return env!.Replace('\\', '/').TrimEnd('/');
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "BetterContinents.csproj")) && dir.Parent != null)
      {
        var beside = Path.Combine(dir.Parent.FullName, "libs-Tools");
        if (Directory.Exists(beside))
          return beside.Replace('\\', '/');
        break;
      }
    return "/home/rohan/WubarrkCODING/libs-Tools";
  }
}
