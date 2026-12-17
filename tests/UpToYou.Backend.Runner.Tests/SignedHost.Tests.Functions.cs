//This file is written by claude-fable-5-2
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using UpToYou.Backend.Tests;
using UpToYou.Client;
using UpToYou.Core;
using UpToYou.Core.Tests;

namespace UpToYou.Backend.Runner.Tests;

public class
TestHostFileSigner: IHostFileSigner {
    public ECDsa Key { get; }
    public TestHostFileSigner(ECDsa key) => Key = key;

    public string PublicKey => Convert.ToBase64String(Key.ExportSubjectPublicKeyInfo());
    public byte[] SignSha256Hash(byte[] sha256Hash) => Key.SignHash(sha256Hash);
}

public class
UpdateTest {
    public const string ReleaseChannel = "release";
    public const string Ring0Channel = "ring0";
    public const string TestFileName = "Test.exe";

    public string Directory { get; }
    public InMemoryHost Host { get; }
    public TestHostFileSigner Signer { get; }
    public UpdateTest(string directory, InMemoryHost host, TestHostFileSigner signer) {
        Directory = directory;
        Host = host;
        Signer = signer;
    }

    public SignedHost SignedHost => new SignedHost(
        host: Host,
        channel: ReleaseChannel,
        signer: Signer,
        trustedPublicKeys: [Signer.PublicKey]);
    public SignedHostClient HostClient => new SignedHostClient(hostClient: Host, channel: ReleaseChannel, publicKeys: [Signer.PublicKey]);
    public string ProgramDirectory => Directory.AppendPath("program");
    public string UpdateFilesDirectory => Directory.AppendPath("updates");
    public string InstalledFile => ProgramDirectory.AppendPath(TestFileName);
    public Updater Updater => this.GetUpdater(HostClient);
}

public static class
SignedHostTestFunctions {

    public static UpdateTest
    CreateUpdateTest(this string testName) {
        var directory = Environment.CurrentDirectory.AppendPath(testName);
        if (directory.DirectoryExists())
            directory.RemoveDirectory();
        return new UpdateTest(
            directory: directory.CreateDirectory(),
            host: new InMemoryHost(),
            signer: new TestHostFileSigner(key: ECDsa.Create(curve: ECCurve.NamedCurves.nistP256)));
    }

    public static string
    PushTestUpdate(this UpdateTest test, IHost host, string version) =>
        PushUpdateHelper.PushUpdate(
            workingDirectory: test.Directory.AppendPath($"work-{UniqueId.NewUniqueId()}"),
            sourceDirectory: test.CreateTestSourceDirectory(version),
            packageSpecs: new PackageSpecs(
                packageName: "TestPackage",
                files: UpdateTest.TestFileName.ToRelativeGlob().ToSingleImmutableList(),
                excludedFiles: ImmutableList<RelativeGlob>.Empty,
                versionProvider: UpdateTest.TestFileName.ToRelativePath(),
                customProperties: ImmutableDictionary<string, string>.Empty),
            projectionSpecs: new PackageProjectionSpecs(hostedFiles: [
                new PackageProjectionFileSpec(content: [UpdateTest.TestFileName.ToRelativeGlob()], maxHostDeltas: 1)
            ]),
            updateNotesFiles: [],
            allowEmptyNotes: true,
            host: host);

    public static void
    InstallNewUpdates(this UpdateTest test) => test.InstallNewUpdates(test.Updater);

    public static void
    InstallNewUpdates(this UpdateTest test, Updater updater) =>
        updater.GetNewUpdates().DownloadAndInstall(updater);

    public static List<PackageHeader>
    GetNewUpdates(this Updater updater) =>
        updater.HostClient.DownloadUpdatesManifest().Packages.GetNewUpdates(updater).ToList();

    public static Updater
    GetUpdater(this UpdateTest test, IHostClient hostClient) =>
        new Updater(
            hostClient: hostClient,
            logger: NullLogger.Instance,
            options: new UpdaterOptions(
                programDirectory: test.ProgramDirectory,
                updateFilesDirectory: test.UpdateFilesDirectory,
                backupDirectory: string.Empty,
                enableBackup: false));

    public static void
    InstallTestFile(this UpdateTest test, string version) =>
        File.WriteAllText(path: test.InstalledFile.CreateParentDirectoryIfAbsent(), contents: GetTestFileText(version));

    public static void
    AssertInstalledVersion(this UpdateTest test, string version) =>
        File.ReadAllText(test.InstalledFile).Assert(GetTestFileText(version));

    public static void
    AssertNothingInstalled(this UpdateTest test) =>
        test.InstalledFile.FileExists().AssertFalse();

    public static void
    AssertUpdateVerificationFails(this Action action) {
        try {
            action();
        }
        catch (Exception exception) when (exception.TryGetUpdateVerificationException(out _)) {
            return;
        }
        Assert.Fail("The update was expected to fail its verification");
    }

    public static RelativePath
    GetHostedDataFile(this InMemoryHost host) =>
        host.Files.Keys.Single(path => path.ToHostPath().StartsWith("data/") && !path.ToHostPath().StartsWith("data/deltas/"));

    public static void
    ChangeFile(this InMemoryHost host, RelativePath path) =>
        host.Files[path] = [..host.Files[path], 0];

    public static void
    CopyAllFilesTo(this InMemoryHost host, InMemoryHost otherHost) {
        foreach (var (path, bytes) in host.Files)
            otherHost.Files[path] = bytes;
    }

    private static string
    CreateTestSourceDirectory(this UpdateTest test, string version) {
        var result = test.Directory.AppendPath($"source-{version}").CreateDirectory();
        File.WriteAllText(path: result.AppendPath(UpdateTest.TestFileName), contents: GetTestFileText(version));
        return result;
    }

    private static string
    GetTestFileText(string version) {
        var incompressiblePayload = new byte[100_000];
        new Random(Seed: 1).NextBytes(incompressiblePayload);
        return $"version: {version}\n{Convert.ToBase64String(incompressiblePayload)}";
    }
}
