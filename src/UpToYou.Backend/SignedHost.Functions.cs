//This file is written by claude-fable-5-2
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UpToYou.Core;

namespace UpToYou.Backend;

public static class
SignedHostFunctions {

    //The files a client reads before it knows any hash of them: the manifest, packages, projections and update notes. Any other file is uploaded as it is.
    public static bool
    RequiresSignatureOnHost(this RelativePath path) {
        var hostPath = path.ToHostPath();
        return hostPath == HostHelper.UpdatesManifestPathOnHost.Value ||
            hostPath.StartsWith(value: "packages/", comparisonType: StringComparison.Ordinal) ||
            hostPath.StartsWith(value: "projections/", comparisonType: StringComparison.Ordinal) ||
            hostPath.StartsWith(value: "notes/", comparisonType: StringComparison.Ordinal);
    }

    //The signature is uploaded before the file: a reader never finds the new content without its signature.
    public static void
    UploadSignedFile(this SignedHost host, RelativePath path, Stream inStream) {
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
        HostHelper.UpdatesManifestPathOnHost.HasSignatureOnHost(allHostFiles: host.GetAllFiles());

    //Signs every file that requires a signature and was never signed, and returns these files. A file changed after it was signed is left as it is: somebody who can't sign changed it. The manifest is signed last: its signature tells that the files it leads to are signed.
    public static List<RelativePath>
    SignUnsignedFiles(this SignedHost host) {
        var allFiles = host.Host.GetAllFiles();
        var result = allFiles
            .Where(path => path.RequiresSignatureOnHost() && !path.HasSignatureOnHost(allHostFiles: allFiles))
            .OrderBy(path => path.ToHostPath() == HostHelper.UpdatesManifestPathOnHost.Value)
            .ToList();
        foreach (var path in result)
            host.SignFile(path);
        return result;
    }

    //Signs the manifest as it is on the host now, whoever changed it.
    public static void
    SignUpdatesManifest(this SignedHost host) => host.SignFile(HostHelper.UpdatesManifestPathOnHost);

    private static void
    SignFile(this SignedHost host, RelativePath path) =>
        host.UploadSignature(path: path, sha256Hash: host.Host.DownloadBytes(path).GetSha256Hash());

    private static bool
    HasSignatureOnHost(this RelativePath path, List<RelativePath> allHostFiles) {
        var signaturePathPrefix = path.GetSignaturePathPrefixOnHost();
        return allHostFiles.Any(file => file.ToHostPath().StartsWith(value: signaturePathPrefix, comparisonType: StringComparison.Ordinal));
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
