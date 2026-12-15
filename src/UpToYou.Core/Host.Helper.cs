using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace UpToYou.Core {
public static class HostHelper {

    internal static RelativePath UpdatesManifestPathOnHost => ".updates.proto.xz".ToRelativePath();
    //Edited by claude-fable-5-2: the directories of the host have names, RequiresSignatureOnHost and IsHostedFileOnHost use them too.
    internal const string PackagesDirectoryOnHost = "packages";
    internal const string ProjectionsDirectoryOnHost = "projections";
    internal const string UpdateNotesDirectoryOnHost = "notes";
    internal const string SignaturesDirectoryOnHost = "signatures";
    internal const string HostedFilesDirectoryOnHost = "data";
    internal static string AllPackagesGlobPattern => $"{PackagesDirectoryOnHost}\\*.package*";
    internal static string AllProjectionsGlobalPattern => $"{ProjectionsDirectoryOnHost}\\*.projection*";

    internal static RelativePath
    GetPackageFileOnHost(this string packageId) => $"{PackagesDirectoryOnHost}/{packageId}.package.proto.xz".ToRelativePath();

    internal static RelativePath
    GetPackageProjectionFileOnHost(this string packageId) => $"{ProjectionsDirectoryOnHost}/{packageId}.projection.proto.xz".ToRelativePath();

    //Added by claude-fable-5-2: the files a client reads before it knows any hash of them: the manifest, packages, projections and update notes.
    public static bool
    RequiresSignatureOnHost(this RelativePath path) {
        var hostPath = path.ToHostPath();
        return hostPath == UpdatesManifestPathOnHost.Value ||
            hostPath.StartsWith(value: $"{PackagesDirectoryOnHost}/", comparisonType: StringComparison.Ordinal) ||
            hostPath.StartsWith(value: $"{ProjectionsDirectoryOnHost}/", comparisonType: StringComparison.Ordinal) ||
            hostPath.StartsWith(value: $"{UpdateNotesDirectoryOnHost}/", comparisonType: StringComparison.Ordinal);
    }

    //Added by claude-fable-5-2
    public static bool
    IsHostedFileOnHost(this RelativePath path) =>
        path.ToHostPath().StartsWith(value: $"{HostedFilesDirectoryOnHost}/", comparisonType: StringComparison.Ordinal);

    //Added by claude-fable-5-2
    internal static string
    ToHostPath(this RelativePath path) => path.Value.Replace(oldChar: '\\', newChar: '/');

    internal static RelativePath
    ToHostedFileSubUrlOnHost(this RelativePath path) => HostedFilesDirectoryOnHost.AppendPath(path.Value).ToRelativePath();

    internal static RelativePath
    ToDeltasSubUrlOnHost(this RelativePath path) => "data\\deltas".AppendPath(path.Value).ToRelativePath();

    internal static RelativePath
    GetPathOnHost(this Package package) => package.Id.GetPackageFileOnHost();

    internal static RelativePath
    GetPathOnHost(this PackageProjection projection) => projection.PackageId.GetPackageProjectionFileOnHost();

    public static List<UpdateNotes>
    DownloadUpdateNotes(this List<PackageHeader> packages, string locale, IHostClient host) =>
        packages.AsParallel().Select(x => x.Name).Distinct()
            .SelectMany(x => host.DownloadUpdateNotes(x, locale)
                .ParseUpdateNotes()
                .Select(y => new UpdateNotes(x, y.version, y.notes))).ToList();
    
    public static List<UpdateNotes>
    DownloadUpdateNotes(this IHostClient host, IEnumerable<string> packageNames, string locale) =>
        packageNames.AsParallel()
            .SelectMany(x => host.DownloadUpdateNotes(x, locale)
                .ParseUpdateNotes()
                .Select(y => new UpdateNotes(x, y.version, y.notes))).ToList();

    public static string
    DownloadUpdateNotes(this IHostClient client, string packageName, string locale) => 
        client.DownloadBytes(GetUpdateNotesFileOnHost(packageName, locale)).Decompress().ToUtf8String();

    internal static RelativePath
    GetUpdateNotesFileOnHost(string packageName, string locale) => $"{UpdateNotesDirectoryOnHost}/{UpdateNotesHelper.GetUpdateNotesFileName(packageName, locale)}.xz".ToRelativePath();

    public static Package
    DownloadPackageById(this string packageId, IHostClient client) =>
        packageId.GetPackageFileOnHost().DownloadPackage(client);

    public static Package
    DownloadPackage(this RelativePath path, IHostClient client) =>
        client
           .DownloadBytes(path)
           .DecompressBasedOnFilePath(path.Value)
           .DeserializeProto<Package>();

    internal static IEnumerable<string>
    DownloadAllHostedFiles(this IEnumerable<PackageProjectionFile> hostedFiles, string outDirectory, IHostClient client) => 
        hostedFiles.AsParallel().Select(x => x.DownloadHostedFile(outDirectory, client));

    internal static PackageProjection 
    DownloadProjection(this Package package, IHostClient client) =>
        package.Id.GetPackageProjectionFileOnHost().DownloadProjection(client);

    internal static PackageProjection
    DownloadProjection(this RelativePath path, IHostClient client) => 
        path.DownloadBytes(client).Decompress().DeserializeProto<PackageProjection>();

    //Edited by claude-fable-5-2: a hosted file is not unpacked before its hash equals the hash in the signed projection.
    internal static string
    DownloadHostedFile(this PackageProjectionFile packageProjectionFile, string outDirectory, IHostClient client) {
        var result = packageProjectionFile.SubUrl.DownloadFile(client, outDirectory);
        if (result.GetFileHash() == packageProjectionFile.FileHash)
            return result;
        result.RemoveFile();
        throw new UpdateVerificationException($"The hash of the hosted file {packageProjectionFile.SubUrl.Value.Quoted()} differs from the hash in the projection");
    }

    public static string
    DownloadFile(this RelativePath path,  IHostClient client, string outDirectory) {
        var outFile =  path.ToAbsolute(outDirectory).CreateParentDirectoryIfAbsent();
        using var fileStream = File.Create(outFile);
        client.DownloadFile(path, fileStream);
        return outFile;
    }
    
    public static string
    DownloadFile(this string path, IHostClient client, string outDirectory) =>
        path.ToRelativePath().DownloadFile(client, outDirectory);
    
    internal static byte[] 
    DownloadBytes(this RelativePath path, IHostClient client) => client.DownloadBytes(path);
    
    internal static byte[]
    DownloadBytes(this IHostClient client, RelativePath path) {
        using var memoryStream = new MemoryStream();
        client.DownloadFile(path, memoryStream);
        return memoryStream.ToArray();
    }

    internal static void 
    DownloadFile(this IHostClient client, RelativePath path, Stream outStream) =>
        client.DownloadFile(path, progress: NullProgress.Instance, CancellationToken.None, outStream);
    
    public static UpdatesManifest
    DownloadUpdatesManifest(this IHostClient client) =>
        UpdatesManifestPathOnHost
            .DownloadBytes(client)
            .Decompress()
            .DeserializeProto<UpdatesManifest>();
    
}
}
