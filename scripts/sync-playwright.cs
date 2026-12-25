// Vendors Playwright's injected script (selector engines, ARIA, expect) for Catchy.Puppeteer from the playwright-core npm
// package, without Node:
//
//   dotnet run scripts/sync-playwright.cs -- <playwright-core version>
//
// Writes src/Catchy.Puppeteer/Vendor/Playwright/: injectedScript.js, VERSION, LICENSE, NOTICE. The script is inside
// lib/coreBundle.js of the package, after the module comment esbuild leaves there. Updating the version is a deliberate,
// reviewed change; the Puppeteer tests run the new copy in a browser.

using System.Formats.Tar;
using System.IO.Compression;
using System.Text;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run scripts/sync-playwright.cs -- <playwright-core version>");
    return 2;
}

var version = args[0];
var output = Path.Combine(FindRepoRoot(), "src", "Catchy.Puppeteer", "Vendor", "Playwright");

using var http = new HttpClient();
var tarballUrl = $"https://registry.npmjs.org/playwright-core/-/playwright-core-{version}.tgz";
Console.WriteLine($"Downloading {tarballUrl}");
var package = await ReadPackageAsync(await http.GetStreamAsync(tarballUrl));

var bundle = Text(package, "package/lib/coreBundle.js");
var injected = ExtractStringLiteralAfter(bundle, "// packages/playwright-core/src/generated/injectedScriptSource.ts");

Recreate(output);
File.WriteAllText(Path.Combine(output, "injectedScript.js"), injected);
File.WriteAllText(Path.Combine(output, "VERSION"), version + "\n");
File.WriteAllText(Path.Combine(output, "LICENSE"), Text(package, "package/LICENSE"));
File.WriteAllText(Path.Combine(output, "NOTICE"), Text(package, "package/NOTICE"));
Console.WriteLine($"injectedScript.js: {injected.Length:N0} chars, playwright-core {version}");
return 0;

static async Task<Dictionary<string, byte[]>> ReadPackageAsync(Stream tgz)
{
    var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
    await using var gzip = new GZipStream(tgz, CompressionMode.Decompress);
    using var tar = new TarReader(gzip);
    while (await tar.GetNextEntryAsync() is { } entry)
    {
        if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) || entry.DataStream is null)
            continue;
        using var buffer = new MemoryStream();
        await entry.DataStream.CopyToAsync(buffer);
        entries[entry.Name] = buffer.ToArray();
    }
    return entries;
}

static string Text(Dictionary<string, byte[]> package, string name) =>
    package.TryGetValue(name, out var bytes)
        ? Encoding.UTF8.GetString(bytes)
        : throw new InvalidOperationException($"'{name}' is not in the package; the package layout changed.");

// The generated module is `var sourceN = '<JS string literal>';` right after its module comment.
static string ExtractStringLiteralAfter(string bundle, string moduleComment)
{
    var at = bundle.IndexOf(moduleComment, StringComparison.Ordinal);
    if (at < 0) throw new InvalidOperationException($"'{moduleComment}' not found; the bundle layout changed.");
    var open = bundle.IndexOf("= '", at, StringComparison.Ordinal);
    if (open < 0) throw new InvalidOperationException($"No string literal after '{moduleComment}'.");

    var result = new StringBuilder();
    for (var i = open + 3; ; i++)
    {
        var c = bundle[i];
        if (c == '\'') return result.ToString();
        if (c != '\\') { result.Append(c); continue; }

        var e = bundle[++i];
        switch (e)
        {
            case 'n': result.Append('\n'); break;
            case 'r': result.Append('\r'); break;
            case 't': result.Append('\t'); break;
            case 'b': result.Append('\b'); break;
            case 'f': result.Append('\f'); break;
            case 'v': result.Append('\v'); break;
            case '0' when !char.IsAsciiDigit(bundle[i + 1]): result.Append('\0'); break;
            case 'x': result.Append((char)Convert.ToInt32(bundle.Substring(i + 1, 2), 16)); i += 2; break;
            case 'u' when bundle[i + 1] == '{':
                var close = bundle.IndexOf('}', i);
                result.Append(char.ConvertFromUtf32(Convert.ToInt32(bundle[(i + 2)..close], 16)));
                i = close;
                break;
            case 'u': result.Append((char)Convert.ToInt32(bundle.Substring(i + 1, 4), 16)); i += 4; break;
            case '\r' when bundle[i + 1] == '\n': i++; break; // line continuation
            case '\n' or '\r': break;                         // line continuation
            default: result.Append(e); break;                 // \' \" \\ \` and identity escapes
        }
    }
}

static void Recreate(string directory)
{
    if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    Directory.CreateDirectory(directory);
}

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "CatchyAssertions.slnx")))
            return dir.FullName;
    throw new InvalidOperationException("Run from inside the Catchy repository.");
}
