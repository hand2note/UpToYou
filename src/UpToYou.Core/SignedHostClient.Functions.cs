//This file is written by claude-fable-5-2
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;

namespace UpToYou.Core;

public static class
SignedHostClientFunctions {

    public static byte[]
    DownloadVerifiedBytes(
        this SignedHostClient client,
        RelativePath path,
        IProgress<long> progress,
        CancellationToken cancellationToken) {
        using var memoryStream = new MemoryStream();
        client.HostClient.DownloadFile(
            path: path,
            progress: progress,
            cancellationToken: cancellationToken,
            outStream: memoryStream);
        var result = memoryStream.ToArray();
        client.VerifySignature(path, result);
        return result;
    }

    public static void
    VerifySignature(this SignedHostClient client, RelativePath path, byte[] bytes) {
        var sha256Hash = bytes.GetSha256Hash();
        var signature = client.DownloadSignature(path, sha256Hash);
        var signedBytes = GetSignedText(
            channel: client.Channel,
            path: path,
            sha256Hash: sha256Hash).Utf8ToBytes();
        if (!client.PublicKeys.Any(publicKey => signedBytes.IsSignedBy(signature: signature, publicKey: publicKey)))
            throw new UpdateVerificationException($"{path.Value.Quoted()} has no signature of a trusted key for the channel {client.Channel.Quoted()}");
    }

    private static byte[]
    DownloadSignature(this SignedHostClient client, RelativePath path, string sha256Hash) {
        try {
            return client.HostClient.DownloadBytes(path: path.GetSignaturePathOnHost(sha256Hash));
        }
        catch (Exception exception) when (exception.IsFileNotFoundOnHost()) {
            throw new UpdateVerificationException($"{path.Value.Quoted()} with the SHA-256 hash {sha256Hash} has no signature on the host", exception);
        }
    }

    public static bool
    IsSignedBy(this byte[] signedBytes, byte[] signature, string publicKey) {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(source: Convert.FromBase64String(publicKey), bytesRead: out _);
        return key.VerifyData(
            data: signedBytes,
            signature: signature,
            hashAlgorithm: HashAlgorithmName.SHA256);
    }

    //The text a signature is made of: the same file in another channel, at another path or with another content has another signature.
    public static string
    GetSignedText(string channel, RelativePath path, string sha256Hash) =>
        string.Join(
            separator: '\n',
            SignedHostClient.SignatureFormat,
            channel,
            path.ToHostPath(),
            sha256Hash);

    //The signature of a file is found by the hash of its content: a file changed on the host has no signature, and the signature of the new content never replaces the one a reader is about to download.
    public static RelativePath
    GetSignaturePathOnHost(this RelativePath path, string sha256Hash) =>
        $"{path.GetSignaturePathPrefixOnHost()}{sha256Hash}.sig".ToRelativePath();

    public static string
    GetSignaturePathPrefixOnHost(this RelativePath path) => $"signatures/{path.ToHostPath()}.";

    public static bool
    TryGetUpdateVerificationException(this Exception exception, out UpdateVerificationException result) {
        result = exception.GetSelfAndInnerExceptions().OfType<UpdateVerificationException>().FirstOrDefault();
        return result != null;
    }

    private static bool
    IsFileNotFoundOnHost(this Exception exception) =>
        exception.GetSelfAndInnerExceptions().Any(inner => inner is FileNotFoundException or HttpRequestException { StatusCode: HttpStatusCode.NotFound });

    private static IEnumerable<Exception>
    GetSelfAndInnerExceptions(this Exception exception) {
        yield return exception;
        IEnumerable<Exception> innerExceptions = exception switch {
            AggregateException aggregateException => aggregateException.InnerExceptions,
            { InnerException: { } innerException } => [innerException],
            _ => []
        };
        foreach (var result in innerExceptions.SelectMany(GetSelfAndInnerExceptions))
            yield return result;
    }
}
