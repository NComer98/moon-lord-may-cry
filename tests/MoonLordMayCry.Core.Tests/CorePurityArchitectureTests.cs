#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MoonLordMayCry.Core.Abstractions;
using Xunit;

namespace MoonLordMayCry.Core.Tests;

public sealed class CorePurityArchitectureTests
{
    private static readonly string[] BannedTokens =
    {
        "Terraria",
        "Microsoft.Xna",
        "ReLogic",
        "Main.rand",
        "DateTime.Now",
        "DateTime.UtcNow",
        "Stopwatch",
        "Thread.Sleep"
    };

    private static readonly string[] BannedAssemblyPrefixes =
    {
        "Terraria",
        "Microsoft.Xna",
        "ReLogic",
        "FNA"
    };

    [Fact]
    public void CoreSourceFiles_HaveNullableEnableAndNoBannedTokens()
    {
        string coreDir = LocateCoreDirectory();
        string[] csFiles = Directory.GetFiles(coreDir, "*.cs", SearchOption.AllDirectories);

        Assert.True(
            csFiles.Length >= 2,
            $"Expected at least 2 .cs files under '{coreDir}', found {csFiles.Length}. See docs/ARCHITECTURE.md §3.");

        var violations = new List<string>();

        foreach (string file in csFiles)
        {
            string relPath = Path.GetRelativePath(coreDir, file);
            string content = File.ReadAllText(file);
            string trimmedStart = StripBomAndLeadingComments(content);

            if (!trimmedStart.StartsWith("#nullable enable", StringComparison.Ordinal))
            {
                violations.Add(
                    $"{relPath}: missing '#nullable enable' at top of file (required for tModLoader RoslynCompile dual-compiler hygiene; see docs/ARCHITECTURE.md §2 & docs/GUARDRAILS.md #5).");
            }

            foreach (string token in BannedTokens)
            {
                if (content.Contains(token, StringComparison.Ordinal))
                {
                    violations.Add(
                        $"{relPath}: contains banned token '{token}' (Core purity violation; see docs/ARCHITECTURE.md §2 & §4 and docs/GUARDRAILS.md #5).");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void CoreAssembly_HasNoEngineReferencesAndNoStaticMutableFields()
    {
        Assembly coreAssembly = typeof(Tick).Assembly;
        var violations = new List<string>();

        foreach (AssemblyName referenced in coreAssembly.GetReferencedAssemblies())
        {
            string name = referenced.Name ?? string.Empty;
            foreach (string prefix in BannedAssemblyPrefixes)
            {
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add(
                        $"Core assembly references banned assembly '{name}' (see docs/ARCHITECTURE.md §4 and docs/GUARDRAILS.md #5).");
                }
            }
        }

        const BindingFlags staticFlags =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        foreach (Type type in coreAssembly.GetTypes())
        {
            if (type.Name == "<>c")
            {
                continue;
            }

            foreach (FieldInfo field in type.GetFields(staticFlags))
            {
                if (!field.IsInitOnly && !field.IsLiteral)
                {
                    violations.Add(
                        $"Type '{type.FullName}' declares non-readonly, non-const static field '{field.Name}' (static mutable state violates determinism; see docs/ARCHITECTURE.md §2 & §4 and docs/GUARDRAILS.md #5).");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    private static string LocateCoreDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string slnPath = Path.Combine(dir.FullName, "MoonLordMayCry.sln");
            string corePath = Path.Combine(dir.FullName, "src", "MoonLordMayCry", "Core");
            if (File.Exists(slnPath) && Directory.Exists(corePath))
            {
                return corePath;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Could not locate 'src/MoonLordMayCry/Core' relative to '{AppContext.BaseDirectory}'. See docs/ARCHITECTURE.md §3.");
    }

    private static string StripBomAndLeadingComments(string content)
    {
        int i = 0;
        if (content.Length > 0 && content[0] == '\uFEFF')
        {
            i = 1;
        }

        while (i < content.Length)
        {
            if (char.IsWhiteSpace(content[i]))
            {
                i++;
                continue;
            }

            if (i + 1 < content.Length && content[i] == '/' && content[i + 1] == '/')
            {
                int newline = content.IndexOf('\n', i + 2);
                i = newline < 0 ? content.Length : newline + 1;
                continue;
            }

            if (i + 1 < content.Length && content[i] == '/' && content[i + 1] == '*')
            {
                int close = content.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = close < 0 ? content.Length : close + 2;
                continue;
            }

            break;
        }

        return content[i..];
    }
}
