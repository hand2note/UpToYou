//This file is written by claude-fable-5-2: a host that signs the manifest, packages, projections and update notes it uploads and verifies the ones it downloads, so a file changed on the host by somebody else is never signed again. A signer holds an ECDSA P-256 key and signs in the IEEE P1363 format. TrustedPublicKeys are the keys whose signatures the host accepts on the files it downloads: the key of the signer and, after a key rotation, the keys before it; a public key is the base64 of its SubjectPublicKeyInfo.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using UpToYou.Core;

namespace UpToYou.Backend;

public interface
IHostFileSigner {
    byte[] SignSha256Hash(byte[] sha256Hash);
}

public class
SignedHost: IHost {
    public IHost Host { get; }
    public string Channel { get; }
    public IHostFileSigner Signer { get; }
    public ImmutableList<string> TrustedPublicKeys { get; }
    public SignedHost(IHost host, string channel, IHostFileSigner signer, ImmutableList<string> trustedPublicKeys) {
        Host = host;
        Channel = channel;
        Signer = signer;
        TrustedPublicKeys = trustedPublicKeys;
    }

    public void
    DownloadFile(RelativePath path, IProgress<long> progress, CancellationToken cancellationToken, Stream outStream) =>
        new SignedHostClient(hostClient: Host, channel: Channel, publicKeys: TrustedPublicKeys).DownloadFile(
            path: path,
            progress: progress,
            cancellationToken: cancellationToken,
            outStream: outStream);

    public void
    UploadFile(RelativePath path, Stream inStream) {
        if (path.RequiresSignatureOnHost())
            this.UploadSignedFile(path, inStream);
        else
            Host.UploadFile(path, inStream);
    }

    public void RemoveFiles(string globPattern) => Host.RemoveFiles(globPattern);
    public bool FileExists(RelativePath path) => Host.FileExists(path);
    public List<RelativePath> GetAllFiles(string globPattern) => Host.GetAllFiles(globPattern);
}
