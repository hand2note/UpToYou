//This file is written by claude-fable-5-2: a client installs an update only when the host was not changed by anybody but the owner of the signing key.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using UpToYou.Backend.Tests;
using UpToYou.Client;
using UpToYou.Core;
using UpToYou.Core.Tests;

namespace UpToYou.Backend.Runner.Tests;

public static class
SignedHostTests {

    [Test]
    public static void
    InstallSignedUpdates() {
        var test = nameof(InstallSignedUpdates).CreateUpdateTest();
        test.PushTestUpdate(host: test.SignedHost, version: "1.0.0.0");
        test.InstallNewUpdates();
        test.AssertInstalledVersion("1.0.0.0");

        test.PushTestUpdate(host: test.SignedHost, version: "2.0.0.0");
        test.InstallNewUpdates();
        test.AssertInstalledVersion("2.0.0.0");
        test.UpdateFilesDirectory.GetAllDirectoryFiles().Any(file => file.IsUnpackedDeltaFile()).AssertTrue("The second update is expected to be installed from a delta");
    }

    [Test]
    public static void
    RefuseChangedHostedFile() {
        var test = nameof(RefuseChangedHostedFile).CreateUpdateTest();
        test.PushTestUpdate(host: test.SignedHost, version: "1.0.0.0");
        test.Host.ChangeFile(path: test.Host.GetHostedDataFile());
        ((Action)test.InstallNewUpdates).AssertUpdateVerificationFails();
        test.AssertNothingInstalled();
    }

    [Test]
    public static void
    RefuseChangedDownloadedFile() {
        var test = nameof(RefuseChangedDownloadedFile).CreateUpdateTest();
        test.PushTestUpdate(host: test.SignedHost, version: "1.0.0.0");
        var updater = test.Updater;
        var difference = updater.GetNewUpdates().Single().GetPackageDifference(updater).DownloadPackageDifference(updater);
        File.AppendAllText(path: test.UpdateFilesDirectory.AppendPath(UpdateTest.TestFileName), contents: "changed");
        ((Action)(() => difference.InstallPackageDifference(updater))).AssertUpdateVerificationFails();
        test.AssertNothingInstalled();
    }

    [Test]
    public static void
    RefuseChangedPackage() {
        var test = nameof(RefuseChangedPackage).CreateUpdateTest();
        var packageId = test.PushTestUpdate(host: test.SignedHost, version: "1.0.0.0");
        test.Host.ChangeFile(path: packageId.GetPackageFileOnHost());
        ((Action)test.InstallNewUpdates).AssertUpdateVerificationFails();
        test.AssertNothingInstalled();
    }

    [Test]
    public static void
    RefuseChangedManifest() {
        var test = nameof(RefuseChangedManifest).CreateUpdateTest();
        test.PushTestUpdate(host: test.SignedHost, version: "1.0.0.0");
        test.Host.ChangeFile(path: HostHelper.UpdatesManifestPathOnHost);
        ((Action)test.InstallNewUpdates).AssertUpdateVerificationFails();
    }

    [Test]
    public static void
    RefuseUpdateOfAnotherChannel() {
        var test = nameof(RefuseUpdateOfAnotherChannel).CreateUpdateTest();
        var ring0Host = new InMemoryHost();
        test.PushTestUpdate(
            host: new SignedHost(
                host: ring0Host,
                channel: UpdateTest.Ring0Channel,
                signer: test.Signer,
                trustedPublicKeys: [test.Signer.PublicKey]),
            version: "1.0.0.0");
        ring0Host.CopyAllFilesTo(test.Host);
        ((Action)test.InstallNewUpdates).AssertUpdateVerificationFails();
    }

    [Test]
    public static void
    RefuseUpdateSignedByAnotherKey() {
        var test = nameof(RefuseUpdateSignedByAnotherKey).CreateUpdateTest();
        test.PushTestUpdate(host: test.SignedHost, version: "1.0.0.0");
        using var anotherKey = ECDsa.Create(curve: ECCurve.NamedCurves.nistP256);
        var updater = test.GetUpdater(hostClient: new SignedHostClient(
            hostClient: test.Host,
            channel: UpdateTest.ReleaseChannel,
            publicKeys: [new TestHostFileSigner(anotherKey).PublicKey]));
        ((Action)(() => test.InstallNewUpdates(updater))).AssertUpdateVerificationFails();
    }

    [Test]
    public static void
    RefuseUnsignedUpdateUntilItIsSigned() {
        var test = nameof(RefuseUnsignedUpdateUntilItIsSigned).CreateUpdateTest();
        var packageId = test.PushTestUpdate(host: test.Host, version: "1.0.0.0");
        ((Action)test.InstallNewUpdates).AssertUpdateVerificationFails();

        test.Host.HasUnsignedUpdatesManifest().Assert(true);
        test.Host.HasUpdatesManifestSignature().Assert(false);
        var signedFiles = test.SignedHost.SignUnsignedFiles();
        signedFiles.Count.Assert(3);
        signedFiles.Last().Assert(HostHelper.UpdatesManifestPathOnHost);
        test.Host.HasUnsignedUpdatesManifest().Assert(false);
        test.SignedHost.SignUnsignedFiles().Count.Assert(0);
        test.InstallNewUpdates();
        test.AssertInstalledVersion("1.0.0.0");

        test.Host.ChangeFile(path: HostHelper.UpdatesManifestPathOnHost);
        test.Host.ChangeFile(path: packageId.GetPackageFileOnHost());
        test.Host.HasUnsignedUpdatesManifest().Assert(true);
        test.Host.HasUpdatesManifestSignature().Assert(true);
        test.SignedHost.SignUnsignedFiles().Count.Assert(0);
        test.Host.HasUnsignedUpdatesManifest().Assert(true);
        test.SignedHost.SignUpdatesManifest();
        test.Host.HasUnsignedUpdatesManifest().Assert(false);
    }

    [Test]
    public static void
    RefuseFileThatIsNeitherSignedNorHosted() {
        var test = nameof(RefuseFileThatIsNeitherSignedNorHosted).CreateUpdateTest();
        test.SignedHost.UploadBytes(path: "other.txt".ToRelativePath(), bytes: [1]);
        ((Action)(() => test.HostClient.DownloadBytes(path: "other.txt".ToRelativePath()))).AssertUpdateVerificationFails();
    }

    [Test]
    public static void
    SkipUpdateToLowerVersion() {
        var test = nameof(SkipUpdateToLowerVersion).CreateUpdateTest();
        test.PushTestUpdate(host: test.SignedHost, version: "2.0.0.0");
        test.InstallTestFile(version: "3.0.0.0");
        test.Updater.GetNewUpdates().Count.Assert(0);
    }

    [Test]
    public static void
    PushUpdateDoesNotSignManifestChangedOnHost() {
        var test = nameof(PushUpdateDoesNotSignManifestChangedOnHost).CreateUpdateTest();
        test.PushTestUpdate(host: test.SignedHost, version: "1.0.0.0");
        test.Host.ChangeFile(path: HostHelper.UpdatesManifestPathOnHost);
        ((Action)(() => test.PushTestUpdate(host: test.SignedHost, version: "2.0.0.0"))).AssertUpdateVerificationFails();
    }

    [Test]
    public static void
    PushUpdateDoesNotBuildDeltaFromChangedHostedFile() {
        var test = nameof(PushUpdateDoesNotBuildDeltaFromChangedHostedFile).CreateUpdateTest();
        test.PushTestUpdate(host: test.SignedHost, version: "1.0.0.0");
        test.Host.ChangeFile(path: test.Host.GetHostedDataFile());
        ((Action)(() => test.PushTestUpdate(host: test.SignedHost, version: "2.0.0.0"))).AssertUpdateVerificationFails();
    }

    [Test]
    public static void
    PushUpdateAfterSigningKeyRotation() {
        var test = nameof(PushUpdateAfterSigningKeyRotation).CreateUpdateTest();
        test.PushTestUpdate(host: test.SignedHost, version: "1.0.0.0");
        var newSigner = new TestHostFileSigner(key: ECDsa.Create(curve: ECCurve.NamedCurves.nistP256));
        var trustedPublicKeys = ImmutableList.Create(test.Signer.PublicKey, newSigner.PublicKey);
        test.PushTestUpdate(
            host: new SignedHost(
                host: test.Host,
                channel: UpdateTest.ReleaseChannel,
                signer: newSigner,
                trustedPublicKeys: trustedPublicKeys),
            version: "2.0.0.0");
        test.InstallNewUpdates(updater: test.GetUpdater(hostClient: new SignedHostClient(
            hostClient: test.Host,
            channel: UpdateTest.ReleaseChannel,
            publicKeys: trustedPublicKeys)));
        test.AssertInstalledVersion("2.0.0.0");
    }

    [Test]
    public static void
    RefusePathOutsideDirectory() {
        var test = nameof(RefusePathOutsideDirectory).CreateUpdateTest();
        Assert.Throws<ArgumentException>(() => "..\\Test.exe".ToRelativePath().ToAbsolute(test.ProgramDirectory));
        Assert.Throws<ArgumentException>(() => "updates/../../Test.exe".ToRelativePath().ToAbsolute(test.ProgramDirectory));
        Assert.Throws<ArgumentException>(() => "C:\\Windows\\Test.exe".ToRelativePath().ToAbsolute(test.ProgramDirectory));

        var sourceFile = test.Directory.AppendPath("source.txt");
        File.WriteAllText(path: sourceFile, contents: "content");
        using var archiveStream = new MemoryStream();
        new[] { (file: sourceFile, archivedEntryName: "../outside.txt") }.ArchiveFilesIntoStream(archiveStream);
        Assert.Catch(() => new MemoryStream(archiveStream.ToArray()).ExtractArchive(test.UpdateFilesDirectory));
        test.Directory.AppendPath("outside.txt").FileExists().AssertFalse();
    }

    [Test]
    public static void
    VerifyFileHashOfPackageWithoutSha256Hash() {
        var test = nameof(VerifyFileHashOfPackageWithoutSha256Hash).CreateUpdateTest();
        test.InstallTestFile(version: "1.0.0.0");
        var packageFile = new PackageFile(
            id: "id",
            path: UpdateTest.TestFileName.ToRelativePath(),
            fileSize: test.InstalledFile.GetFileSize(),
            fileHash: test.InstalledFile.GetFileHash(),
            fileVersion: null,
            fileSha256Hash: null);
        packageFile.VerifyFileHash(file: test.InstalledFile);
        test.InstallTestFile(version: "2.0.0.0");
        ((Action)(() => packageFile.VerifyFileHash(file: test.InstalledFile))).AssertUpdateVerificationFails();
    }
}
