//This file is written by claude-fable-5-2
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UpToYou.Core;

namespace UpToYou.Backend;

public static class
SignedHostFunctions {

    //The signature is uploaded before the file: a reader never finds the new content without its signature.
    public static void
    UploadSignedFile(this SignedHost host, RelativePath path, Stream inStream) {
        if (!path.RequiresSignatureOnHost()) {
            host.Host.UploadFile(path, inStream);
            return;
        }
        using var memoryStream = new MemoryStream();
        inStream.CopyTo(memoryStream);
        var bytes = memoryStream.ToArray();
        host.UploadSignature(path: path, sha256Hash: bytes.GetSha256Hash());
        host.Host.UploadBytes(path, bytes);
    }

    //True when the host has a manifest whose current content has no signature: the manifest was never signed, or it was changed without signing.
    public static bool
    HasUnsignedUpdatesManifest(this IHost host) {
        var path = HostHelper.UpdatesManifestPathOnHost;
        return host.FileExists(path) &&
            !host.FileExists(path.GetSignaturePathOnHost(sha256Hash: host.DownloadBytes(path).GetSha256Hash()));
    }

    //True when a manifest of the host was signed at least once, whatever its content was.
    public static bool
    HasUpdatesManifestSignature(this IHost host) =>
        host.GetAllFiles().Any(path => path.ToHostPath().StartsWith(
            value: $"{HostHelper.SignaturesDirectoryOnHost}/{HostHelper.UpdatesManifestPathOnHost.Value}.",
            comparisonType: System.StringComparison.Ordinal));

    //Signs every file that requires a signature and has none, and returns these files. The manifest is signed last: its signature tells that the files it leads to are signed.
    public static List<RelativePath>
    SignUnsignedFiles(this SignedHost host) {
        var allFiles = host.Host.GetAllFiles();
        var allHostPaths = new HashSet<string>(collection: allFiles.Select(path => path.ToHostPath()));
        var result = new List<RelativePath>();
        foreach (var path in allFiles
            .Where(path => path.RequiresSignatureOnHost())
            .OrderBy(path => path.ToHostPath() == HostHelper.UpdatesManifestPathOnHost.Value)) {
            var sha256Hash = host.Host.DownloadBytes(path).GetSha256Hash();
            if (allHostPaths.Contains(path.GetSignaturePathOnHost(sha256Hash).ToHostPath()))
                continue;
            host.UploadSignature(path: path, sha256Hash: sha256Hash);
            result.Add(path);
        }
        return result;
    }

    private static void
    UploadSignature(this SignedHost host, RelativePath path, string sha256Hash) {
        var signedText = SignedHostClientFunctions.GetSignedText(
            channel: host.Channel,
            path: path,
            sha256Hash: sha256Hash);
        host.Host.UploadBytes(
            path: path.GetSignaturePathOnHost(sha256Hash),
            bytes: host.Signer.SignSha256Hash(SHA256.HashData(signedText.Utf8ToBytes())));
    }
}
