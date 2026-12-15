//This file is written by claude-fable-5-2
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;

namespace UpToYou.Core;

public static class
SignedHostClientFunctions {

    //A hosted file is downloaded as it is: DownloadHostedFile compares it with the hash in the signed projection. Any other file is downloaded only with a signature of a trusted key.
    public static void
    DownloadVerifiedFile(
        this SignedHostClient client,
        RelativePath path,
        IProgress<long> progress,
        CancellationToken cancellationToken,
        Stream outStream) {
        if (path.IsHostedFileOnHost()) {
            client.HostClient.DownloadFile(
                path: path,
                progress: progress,
                cancellationToken: cancellationToken,
                outStream: outStream);
            return;
        }
        if (!path.RequiresSignatureOnHost())
            throw new UpdateVerificationException($"{path.Value.Quoted()} is neither a signed file nor a hosted file of updates");
        using var memoryStream = new MemoryStream();
        client.HostClient.DownloadFile(
            path: path,
            progress: progress,
            cancellationToken: cancellationToken,
            outStream: memoryStream);
        var bytes = memoryStream.ToArray();
        client.VerifySignature(path, bytes);
        outStream.Write(
            buffer: bytes,
            offset: 0,
            count: bytes.Length);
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
        $"{HostHelper.SignaturesDirectoryOnHost}/{path.ToHostPath()}.{sha256Hash}.sig".ToRelativePath();

    public static bool
    TryGetUpdateVerificationException(this Exception exception, out UpdateVerificationException result) {
        result = default;
        if (exception is UpdateVerificationException verificationException) {
            result = verificationException;
            return true;
        }
        if (exception is AggregateException aggregateException) {
            foreach (var innerException in aggregateException.InnerExceptions)
                if (innerException.TryGetUpdateVerificationException(out result))
                    return true;
            return false;
        }
        return exception.InnerException != null && exception.InnerException.TryGetUpdateVerificationException(out result);
    }

    private static bool
    IsFileNotFoundOnHost(this Exception exception) =>
        exception is FileNotFoundException or HttpRequestException { StatusCode: HttpStatusCode.NotFound } ||
        exception is AggregateException aggregateException && aggregateException.InnerExceptions.Any(IsFileNotFoundOnHost);
}
