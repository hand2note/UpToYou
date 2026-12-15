using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.Contracts;
using System.Linq;
using ProtoBuf;
#pragma warning disable 8618

namespace UpToYou.Core {
    
[ProtoContract]
public class Package {
    [ProtoMember(1)] public PackageHeader Header { get; }
    [ProtoMember(2)] public ImmutableDictionary<RelativePath, PackageFile> Files { get; }
    public Package(PackageHeader header, ImmutableDictionary<RelativePath, PackageFile> files) {
        Header = header;
        Files = files;
    }

    protected Package() => Files = ImmutableDictionary<RelativePath, PackageFile>.Empty;

    public string Id => Header.Id;
    public Version Version => Header.Version;
    public string Name => Header.Name;

    //Edited by claude-fable-5-2: built on the first use, a package read from a host is created without the constructor and had no dictionary.
    private Dictionary<string, PackageFile>? _idToFile;
    private Dictionary<string, PackageFile> IdToFile => _idToFile ??= Files.Values.ToDictionary(x => x.Id, x => x);
    public PackageFile GetFileById(string id) => IdToFile.TryGetValue(id, out var res) ? res : throw new InvalidOperationException($"PackageFile with id = {id.Quoted()} not found");
    public PackageFile? TryGetFileById(string id) => IdToFile.TryGetValue(id, out var res) ? res : null;
    public PackageFile? TryGetFileByPath(RelativePath path) => Files.TryGetValue(path, out var res) ? res : null;
    public PackageFile GetFileByPath(RelativePath path) => Files.TryGetValue(path, out var res) ? res : throw new InvalidOperationException($"File by path {path.Value.Quoted()} not found");

    internal IEnumerable<PackageFile> 
    GetFiles(RelativeGlob glob) => 
        Files.Values.Where(x => x.Path.Matches(glob));

    public override string ToString() => Header.ToString();
}

[ProtoContract(SkipConstructor = true)]
public class
PackageFile {
    [ProtoMember(1)] public string Id {get;}
    [ProtoMember(2)] public RelativePath Path {get;}
    [ProtoMember(3)] public long FileSize {get;}
    [ProtoMember(4)] public string FileHash {get;}
    [ProtoMember(5)] public Version? FileVersion {get;}
    //Added by claude-fable-5-2: null in the packages published before the updates were signed, FileHash is MD5.
    [ProtoMember(6)] public string? FileSha256Hash {get;}
    public PackageFile(string id, RelativePath path, long fileSize, string fileHash, Version? fileVersion, string? fileSha256Hash) {
        Id = id;
        Path = path;
        FileSize = fileSize;
        FileHash = fileHash;
        FileVersion = fileVersion;
        FileSha256Hash = fileSha256Hash;
    }
    
    public string GetFile(string srcDir) => Path.ToAbsolute(srcDir);
    public override string ToString() => Path.Value;
}

[ProtoContract]
public class
PackageHeader: IHasCustomProperties{
    [ProtoMember(1)] public string Id { get; }
    [ProtoMember(2)] public string Name { get; }
    [ProtoMember(3)] public Version Version { get; }
    [ProtoMember(4)] public DateTime DatePublished { get; }
    [ProtoMember(5)] public PackageFile VersionProviderFile { get; }
    [ProtoMember(6)] public ImmutableDictionary<string, string> CustomProperties { get; }
    public PackageHeader(string id, string name, Version version, DateTime datePublished, PackageFile versionProviderFile, ImmutableDictionary<string, string> customProperties) {
        Id = id;
        Name = name;
        Version = version;
        DatePublished = datePublished;
        VersionProviderFile = versionProviderFile;
        CustomProperties = customProperties;
    }

    protected PackageHeader() => CustomProperties = ImmutableDictionary<string, string>.Empty;

    public bool 
    IsSamePackage(PackageHeader other) =>
        Version == other.Version &&
        Name == other.Name;

    public bool 
    IsSamePackage(Version version, string? name) =>
        Version.VersionEquals(version) && (string.IsNullOrWhiteSpace(Name) ? string.IsNullOrWhiteSpace(name) :  Name == name);

    public override string ToString() => $"{Name}, {Version}";
}



}
