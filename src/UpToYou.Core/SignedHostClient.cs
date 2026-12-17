//This file is written by claude-fable-5-2: the manifest, packages, projections and update notes of a host are signed, a client refuses them without a signature of a trusted key. Hosted files are not signed, they are verified by the hashes in the signed projection and package.
//A signature is an ECDSA P-256 signature (IEEE P1363 format) of the text that names the channel, the path and the SHA-256 hash of the file, see GetSignedText. A public key is the base64 of its SubjectPublicKeyInfo.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;

namespace UpToYou.Core;

public class
SignedHostClient: IHostClient {
    public const string SignatureFormat = "UpToYou file signature 1";

    public IHostClient HostClient { get; }
    public string Channel { get; }
    public ImmutableList<string> PublicKeys { get; }
    public SignedHostClient(IHostClient hostClient, string channel, ImmutableList<string> publicKeys) {
        HostClient = hostClient;
        Channel = channel;
        PublicKeys = publicKeys;
    }

    public void
    DownloadFile(RelativePath path, IProgress<long> progress, CancellationToken cancellationToken, Stream outStream) {
        if (path.IsHostedFileOnHost())
            HostClient.DownloadFile(
                path: path,
                progress: progress,
                cancellationToken: cancellationToken,
                outStream: outStream);
        else
            outStream.Write(buffer: this.DownloadVerifiedBytes(
                path: path,
                progress: progress,
                cancellationToken: cancellationToken));
    }
}

public class
UpdateVerificationException: Exception {
    public UpdateVerificationException(string message): base(message) { }
    public UpdateVerificationException(string message, Exception innerException): base(message, innerException) { }
}
