//This file is written by claude-fable-5-2: a host that signs the manifest, packages, projections and update notes it uploads and verifies the ones it downloads, so a file changed on the host by somebody else is never signed again. A signer holds an ECDSA P-256 key: PublicKey is the base64 of its SubjectPublicKeyInfo, signatures are in the IEEE P1363 format.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UpToYou.Core;

namespace UpToYou.Backend;

public interface
IHostFileSigner {
    string PublicKey { get; }
    byte[] SignSha256Hash(byte[] sha256Hash);
}

public class
SignedHost: IHost {
    public IHost Host { get; }
    public string Channel { get; }
    public IHostFileSigner Signer { get; }
    public SignedHost(IHost host, string channel, IHostFileSigner signer) {
        Host = host;
        Channel = channel;
        Signer = signer;
    }

    public SignedHostClient HostClient => new SignedHostClient(hostClient: Host, channel: Channel, publicKeys: [Signer.PublicKey]);

    public void
    DownloadFile(RelativePath path, IProgress<long> progress, CancellationToken cancellationToken, Stream outStream) =>
        HostClient.DownloadFile(path: path, progress: progress, cancellationToken: cancellationToken, outStream: outStream);

    public void
    UploadFile(RelativePath path, Stream inStream) => this.UploadSignedFile(path, inStream);

    public void RemoveFiles(string globPattern) => Host.RemoveFiles(globPattern);
    public bool FileExists(RelativePath path) => Host.FileExists(path);
    public List<RelativePath> GetAllFiles(string globPattern) => Host.GetAllFiles(globPattern);
}
