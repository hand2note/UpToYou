using System;
using System.Linq;
using CommandLine;
using Microsoft.Extensions.Logging;
using UpToYou.Core;

namespace UpToYou.Backend.Runner {
[Verb("RemovePackage")]
public class RemovePackageOptions {

    [Value(0), Option(Required = true)]
    public string PackageVersion { get; }

    [Value(1), Option(Required = true)]
    public string PackageName { get; }
    
    [Option(Required = true)]
    public string AzureRootContainer {get;}
    
    [Option(Required = true)]
    public string AzureConnectionString {get;}
    public RemovePackageOptions(string packageVersion, string packageName, string azureRootContainer, string azureConnectionString) {
        PackageVersion = packageVersion;
        PackageName = packageName;
        AzureRootContainer = azureRootContainer;
        AzureConnectionString = azureConnectionString;
    }
}

public static class 
RemovePackageModule {
    public static void 
    RemovePackage(this RemovePackageOptions options) {

        var logger = new ConsoleLogger();
        var host = new AzureBlobStorage(new AzureBlobStorageOptions(rootContainer: options.AzureRootContainer, connectionString: options.AzureConnectionString));

        var packages = host.DownloadAllPackages().ToList();
        logger.LogInformation($"Downloaded {packages.Count} packages");

        var packageToRemove = packages.FirstOrDefault(x => x.Header.IsSamePackage(options.PackageVersion.ParseVersion(), options.PackageName));
        if (packageToRemove== null)
            throw new InvalidOperationException($"Package {options.PackageName} {options.PackageVersion} not found on the host.");

        logger.LogInformation($"Package to remove found: id={packageToRemove.Id}, name={packageToRemove.Header.Name}, version={packageToRemove.Version}, dateBuilt={packageToRemove.Header.DatePublished}");

        host.RemovePackage(packageToRemove.Id);
        logger.LogInformation($"Package {packageToRemove.Header.Name} {packageToRemove.Version} built on {packageToRemove.Header.DatePublished} has been removed from the host");
        //Edited by claude-fable-5-2: host.RemovePackage has removed the package from the manifest, a second removal here found nothing and logged a warning.
    }
}

}
