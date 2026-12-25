# Sundew.Packaging

## **Sundew.Packaging.Publish**

## **1. Description**
Sundew.Packaging.Publish is an automatic package publisher that can work standalone locally or integrated as a part of a CI/CD pipeline.
- Automation for multi-repos
- Publish prerelease package to local NuGet feed
- Publish to official NuGet feed (or default push source)
- Customizable publish for CI based on development, integration, production stages
- Automated patch and prerelease versioning
- Local debug support
- Local Paket support with PaketLocalUpdate tool: 

## **2. Setup**
Sundew.Packaging.Publish is available on NuGet at: https://www.nuget.org/packages/Sundew.Packaging.Publish

### **2.1 Disabling Sundew.Packaging.Publish**
There are two ways to disable the automatic publishing.
- Define constant **DISABLE_SPP** - Disables Sundew.Packaging.Publish entirely
- Set MSBuild property **SppEnablePublish** to false - Disables publish
- Define constant **SPP_DISABLE_PUBLISH** - Same as above

## **3. Local builds**
Local builds are NuGet packages that are deployed to the local machine. This allows the packages to be consumed instantenously by other projects.

### **3.1 Setting up local builds**
Sundew.Packaging.Publish produced local builds and outputs them to the default local source: **(%LocalAppData%\Sundew.Packaging.Publish\packages)**.
The are a number of ways to enable local builds
1. Place an empty SppWorkLocally.user in the solution directory (Should not be checked in).
2. Set the MSBuild property SppWorkLocally to true in a .props.user file (Should not be checked in).
3. If GeneratePackageOnBuild is explicitly set to true, local builds are enabled.

### **3.2 Local source from NuGet.config**
NuGet.config provides a hierarical way of configuring NuGet from the local solution folder to the machinewide settings.  
During build, the used local source will be added to the ApplicationData specific NuGet.config with the name: **Local-SPP** (If the name does not already exist).  
This allows the default local source to be overwritten by adding a package source named **Local-SPP**.  
Use the NuGet commandline to modify the settings: https://docs.microsoft.com/en-us/nuget/consume-packages/configuring-nuget-behavior

### **3.3 Local source from project**
The local source can also be overwritten by settings the **SppLocalSource** MSBuild property.

### **3.4 Stable local builds**
Local build can be created with a stable version number by setting the  **SppSourceName** MSBuild property to: **local-stable**

### **3.5 Publishing local builds**
Local builds can also be published by setting the **SppSourceName** MSBuild property.  
Valid values are:
- **default** - Creates a prerelease build and publishes it to the default push source.
- **default-stable** - Same as a above, but with a stable build.

For this to work, the default push source must be configured in NuGet.config: https://docs.microsoft.com/en-us/nuget/consume-packages/configuring-nuget-behavior#nugetdefaultsconfig-settings

For example it would be possible to create additional build configurations within the csproj (Release-Stable, Prerelease), which would set the **SppStageName** property accordingly.

### **3.6 Versioning**
Local source packages are per default versioned as prerelease package and will have a postfix appended to the configured version number: **u&lt;UTC-TIME&gt;-pre**

When a feed cannot be read, e.g. offline, a build with Sundew.Packaging.Publish gives a warning and determines the version without that feed, so the version may be too low.

### **3.7 Debugging support**
Local builds by default output .pdb files to the default symbol cache directory **%LocalAppData%\Temp\SymbolCache)**.
To change the symbol cache directory, set the **SppSymbolCacheDir** MSBuild property or configure in NuGet.config under "config" - add - "symbolCacheDir"

For debugging to work in Visual Studio the symbol cache path should be set up under: DEBUG - Options - Symbols - Cache symbols in this directory.  
To disable this option, define the constant: **SPP_DISABLE_COPY_LOCAL_SOURCE_PDB** or set the MSBuild property: **SppCopyLocalSourcePdbToSymbolCache** to false.

### **3.8 Release tags and release notes**
Set **SppReleaseTagFormat** (e.g. ```v.{Version}```) to take the base of the version from the git tags of the releases and the release notes from the commit messages. Empty (the default) leaves versioning exactly as without it.
- **Base**: the highest stable version (no prerelease label) of the tags that match the format and are merged into HEAD (what ```git tag --merged HEAD --list v.*``` lists), and of the pending markers merged into HEAD (below). The part of the tag in place of **{Version}** is parsed as a NuGet version.
- **Version**: the versioning mode runs over max(**Version** of the project, the base) by Major.Minor(.Patch), and the base counts as a release of its line, as if a feed contained it.
  E.g. **Version** 18.0.0 and the tag ```v.18.0.5``` give 18.0.6 (locally 18.0.6-u&lt;UTC&gt;-local) also when no feed has 18.0.5, a feed with 18.0.7 still gives 18.0.8, and **Version** 19.0.0 gives 19.0.0 as without tags.
  With **SppPatchStep** 10 or 100 the next ordinary patch is the next multiple of the step instead (tag ```v.18.0.10``` gives 18.0.20), and a build on a hotfix branch that has diverged from a newer release of the line is a hotfix of the base (18.0.11), see [3.9 Patch steps and hotfixes](#39-patch-steps-and-hotfixes).
- **Taken versions**: the stable versions of all release tags and pending markers count as released, on any line and also when they are not merged into HEAD, as if a feed contained them. So a build never computes the version of a release that was tagged on another branch and that no feed shows yet.
  E.g. **Version** 18.0.0, ```v.18.0.5``` merged into HEAD and ```v.18.0.6``` on another branch give 18.0.7.
  This holds for **AutomaticLatestPatch** and **AutomaticLatestRevision**. **IncrementPatchIfStableExistForPrerelease** only looks at the version it runs over: a prerelease gets the next patch when that version is taken, even if the next patch is taken too, and a stable build keeps the number. The other modes and **SppVersionFormat** take the number of the project literally, as without tags.
  When such a version decides the number, the build logs it, e.g. ```SPP: Versioning above 18.0.6, which is taken by a release tag``` or ```... which is reserved by a pending marker```.
- **Pending markers**: Versioneer (```vnr```) reserves a stable version before the release is built, with a git reference that has the name of the tag to come, e.g. ```refs/versioneer/pending/v.18.0.6```. When the release is tagged, the marker is deleted. After a failed release it stays, and its version is not used again.
  A marker counts for the base, the taken versions and hotfixes like a release tag, but it is no release: the release notes only follow the tags. A marker whose version has a tag, on any commit, is a leftover, and only the tag counts.
  **SppReleaseMarkerPrefix** (default ```refs/versioneer/pending/```) is where the markers are; it must be the ```markerPrefix``` of ```versioneer.yml```. Without markers nothing changes, and no network is used: only the markers in the local repository count.
  A clone does not have them, since ```git clone``` and ```git fetch``` only bring branches and tags. To get them, run this once in the clone; every ```git fetch``` without a branch name then brings the markers too:
  ```
  git config --add remote.origin.fetch "+refs/versioneer/pending/*:refs/versioneer/pending/*"
  git config remote.origin.prune true
  ```
  The second line removes the markers that are gone from the remote, and also the ones that were only made locally. It applies to remote-tracking branches too. Without it an abandoned marker keeps its version taken in that clone.
- Without git, outside a repository, in a shallow clone (its truncated history lacks tags and gives wrong notes; check out with ```fetch-depth: 0``` or run ```git fetch --unshallow --tags```) or when git fails,
  the version is computed as without **SppReleaseTagFormat**, no release notes are generated, and a low-importance message says why. When no tag or marker is merged into HEAD, there is no base, but the versions on other branches are still taken, and the message says so.
  **SppForceVersion** still wins and is not compared with the taken versions.
- **Release notes**: unless **SppGenerateReleaseNotes** is ```false``` or the project sets **PackageReleaseNotes**, the package release notes are made from the ```Release-Note:``` trailers (**SppReleaseNoteTrailer**) of the commits in the history of HEAD:
  ```
  Added MultiLock

  Release-Note: MultiLock
  Release-Note: .NET 11 support
  ```
  A note belongs to the lowest stable release tag that contains its commit (the release that shipped it first, so a fix merged from a maintenance line is listed once, under that line), and notes that no release contains yet belong to the version being built. A pending marker releases nothing: the notes of a failed release appear under the release that ships its commits.
  The text has one line per Major.Minor, newest first, with the notes in commit order and without duplicates, in the style of hand-written Sundew release notes:
  ```
  18.1 - MultiLock, .NET 11 support
  18.0 - Weak event concept
  ```
- **SppReleaseNotesFile**: when set and the file exists, its text becomes **PackageReleaseNotes** (in CI, the file written by ```spt release-notes```, see [4.3 spt release-notes](#43-spt-release-notes)); it works with or without **SppReleaseTagFormat**.
  A project's own **PackageReleaseNotes** is never overwritten.
- **Speed**: the base, the notes, the taken versions and the releases of the base's line that are not merged into HEAD (for hotfixes) come from one ```git log``` and are cached per project in ```obj/<Configuration>/<Project>.spprh```. The cache is used while the files of the repository say nothing changed: the content of HEAD, the branch it points to (its file or its line in packed-refs),
  the length and time of packed-refs, the names and times of the files under refs/tags and under **SppReleaseMarkerPrefix**, whether the repository is shallow, the tag format, the marker prefix, the trailer and the version of Sundew.Packaging.Publish. These files are read directly (also through the .git file of a linked work tree or a submodule), so a build with a valid cache runs no git process.
  A repository with reftable references is not cached; git runs on every build. A shallow clone is neither read nor cached. The ```u<UTC>``` timestamp of a prerelease is never cached.
- **Visual Studio**: HEAD, the current branch file, packed-refs and the files under refs/tags and under **SppReleaseMarkerPrefix** are added as **UpToDateCheckInput** items, so a commit, a checkout or a fetched tag or marker builds the project again and gives it a new version.

### **3.9 Patch steps and hotfixes**
**SppPatchStep** (```1```, the default, ```10``` or ```100```; ```spt``` ```--patch-step```) makes **AutomaticLatestPatch** count ordinary patches in steps, leaving room for hotfixes of older releases:
with 10, the ordinary patches are 1.3.0, 1.3.10, 1.3.20, and 1.3.11 to 1.3.19 are the room for hotfixes of 1.3.10. A step of 1 leaves no room and is exactly the versioning without a step. Any other value is a build error.
- **Ordinary patch**: the next multiple of the step after the latest stable version of the line, where the latest is the highest of the feeds' newest stable version of the Major.Minor, the release tag base and the taken versions of the Major.Minor (as in [3.8](#38-release-tags-and-release-notes)): ```(latest.Patch / step + 1) * step```.
  So 1.3.10 and 1.3.11 both give 1.3.20 (never 1.3.21). A minor or major bump starts the new line at .0, and a line with no stable version yet starts at the project's **Version**, as without a step. The step applies below 1.0 too.
  Only **AutomaticLatestPatch** uses the step; **AutomaticLatestRevision**, **IncrementPatchIfStableExistForPrerelease**, **AlwaysIncrementPatch** and **NoChange** ignore it.
- **Hotfix**: the release tag base with the next patch (base 1.3.10 gives 1.3.11), also when the feeds have a higher version of the line.
- **Hotfix branches**: a stage pattern (**SppProduction**, **SppIntegration**, **SppDevelopment**, and ```spt``` ```stage```/```stage-build``` ```--production```, ```--integration```, ```--development```) may contain a named group ```Hotfix```,
  as it may contain ```Prefix``` and ```Postfix``` (see [4.1.1](#411-stage-selection)), e.g. ```refs/(heads/release/.+|tags/release|heads/(?<Hotfix>hotfix/.+))```.
  When the stage is selected and the group took part in the match (also when it captured an empty string), the build is on a **hotfix branch**, and only there is a hotfix detected.
  A build that ```spt``` promotes to production (```--build-promotion-regex```, e.g. ```=> release``` in the commit message) is on a hotfix branch when the production pattern matches its ref with the ```Hotfix``` group taking part (or when the promotion regex's own ```Hotfix``` group took part in its match).
  Without a ```Hotfix``` group no build is a hotfix unless it is forced (**SppHotfix** ```auto``` or ```true```); local builds match no stage, so they are not hotfixes either.
  The reason: a release tagged on a branch that is later squash-merged or rebased into main leaves its tag's commit outside main's history, so main would look diverged and, with step 10, release 1.3.1, 1.3.2, ... instead of 1.3.20.
  ```spt stage --stage-file``` writes ```"hotfixBranch": true``` (```false``` otherwise) into the stage file, and ```spt version``` and Versioneer's ```vnr``` take it from there.
- **SppHotfix** (```spt``` ```--hotfix```) decides whether the build is a hotfix:
  - empty (the default): as the stage says. On a hotfix branch the hotfix is detected (below); any other build is not a hotfix.
  - ```auto``` (any case): detected, also when the build is not on a hotfix branch.
  - ```true```: a hotfix of the base, without detection. It needs a step of 10 or 100 and a base (a release tag or pending marker merged into HEAD, or ```spt version --base```); otherwise it is an error.
  - ```false```: an ordinary version, also on a hotfix branch.

  The build logs why, e.g. ```Hotfix: on hotfix branch (stage production matched Hotfix), detecting```, ```Hotfix: not a hotfix branch, so not a hotfix``` or ```Hotfix: SppHotfix auto: detecting although not a hotfix branch```.
  With step 1 a hotfix is impossible: a hotfix branch is an ordinary build (no error, nothing logged), and ```true``` is an error.
- **Detection** from the release tags (**SppReleaseTagFormat**): with a step above 1, HEAD is a hotfix of its base when a stable release tag or pending marker of the base's Major.Minor that is not merged into HEAD is at or above the next ordinary patch after the base
  (e.g. ```v.1.3.20``` for base 1.3.10) and HEAD is not an ancestor of the commit of any of them (HEAD has diverged from all of them). When HEAD is an ancestor of one of them, the build is a stale run of older history and versions as an ordinary patch.
  A tag in the base's own room (another hotfix of the base, e.g. ```v.1.3.11``` on another branch) does not make HEAD a hotfix, and a hotfix merged back into main makes it the base of main, whose next ordinary patch is then 1.3.20.
  A version format (**SppVersionFormat**, ```--version-format```) or another versioning mode than **AutomaticLatestPatch** is never detected as a hotfix.
  A detected hotfix that moves to a newer line, with a minor or major bump (```spt version --bump```) or a project **Version** on a newer Major.Minor than the base (a hotfix branch at 1.4 while main released 1.3.20), cannot be a hotfix.
  A prerelease then versions as an ordinary version of the new line, since it is only a preview. A stable release is refused, so that a person decides: on a hotfix branch, keep the change to a patch, or set **SppHotfix** to ```false``` to release the ordinary version of the new line.
  Versioneer's ```vnr conclude``` refuses the same case for the same reason.
- A hotfix is refused (a build error, or a non-zero exit code of ```spt version```) when a stable version is already in the base's room, on a feed, as a release tag or as a pending marker (a second hotfix branch off the same release),
  or when the room is full (base 1.3.19 with step 10). The message says what to do: build from a commit that contains the existing hotfix, or release an ordinary patch or minor from main.
  Prereleases in the room do not refuse it. A requested hotfix (```true```) is also refused with a minor or major bump, a project **Version** on a newer Major.Minor than the base, a version format, or another versioning mode than **AutomaticLatestPatch**: a hotfix can only be a patch.
- A prerelease of a hotfix is the hotfix's patch with the usual prerelease postfix, e.g. 1.3.11-u&lt;UTC&gt;-ci, which sorts below the ordinary 1.3.20-u&lt;UTC&gt;-ci.
  It needs a prerelease stage whose pattern has a ```Hotfix``` group that matched (or **SppHotfix** ```auto``` or ```true```), e.g. ```refs/heads/(?:feature/(?<Postfix>.+)|(?<Hotfix>fix/.+))``` for **SppDevelopment**.
- **SppForceVersion** still wins: in CI the version computed by ```vnr conclude``` or ```spt version``` is passed through it, so the hotfix decision is made in that step.

## **4. CI builds**
The difference to local builds is that CI builds are typically configuring a number of MSBuild properties on the build server

### **4.1 Staging sources with Stage Matchers**
Stage Matchers are used to determine the source for publishing packages.  
The following stages are supported: **Production**, **Integration**, **Development**.

The sources can be defined by setting the following MSBuild properties:
- **SppProduction**
- **SppIntegration**
- **SppDevelopment**

All three follow the format:
```
StageMatcherRegex=>[#StagingName][&PrereleaseVersionFormat] [ApiKey@]SourceUri[ {LatestVersionUri} ][ | [SymbolApiKey@]SymbolSourceUri].
```
**StagingName** can be used to override the default staging names.  
**PrereleaseVersionFormat** and **MetadataFormat** can be used to change how the prerelease part of the version is created:
  - **{0,Stage}** - Stage name
  - **{1,DateTime}** - DateTime.UtcNow formatted as yyyyMMdd-HHmmss
  - **{2,DateTimeValue}** - DateTime.UtcNow
  - **{3,Prefix}** - Prefix (The value of the optional Prefix group in the SourceMatcherRegex)
  - **{4,Postfix}** - Postfix (The value of the optional Postfix group in the SourceMatcherRegex)
  - **{5,Metadata}** - Metadata
  - **{6,Parameter}** - The value of the SppParameter MSBuild property (Can be used to pass in a git hash etc.)
  The following command can be used to get the short hash and send it to a GitHub Action output using git and [CommandlineBatcher](https://github.com/sundews/CommandlineBatcher) (cb).
```git rev-parse --short=10 HEAD | cb -c "|::set-output name=git_hash::{0}" --batches-stdin```

Leading and trailing dashes "-" will be trimmed.

#### **4.1.1 Stage selection**
The stage selecting is made in combination of the StageMatcherRegex and the **SppStageName** MSBuild property.  
The regexes will be evaluated in the order as listed above.

The StageMatcherRegex can be used to match the current branch (must be passed into MSBuild via build server) to decide which source to publish to and map to a staging name for the version prefix. The regex also supports a Hotfix group, which marks the hotfix branches of the stage (see [3.9 Patch steps and hotfixes](#39-patch-steps-and-hotfixes)), and two groups (Prefix and Postfix), which if found will be included in the prerelease version according to the following format:
**[&lt;Prefix&gt;-]u&lt;UTC&gt;-&lt;StagingName&gt;[-&lt;Postfix&gt;]**.

Note that using the prefix may break how NuGet clients may automatically find the latest version based on Staging name and timestamp.

#### **4.1.3 Sample set up:**
**SppStageName** = vcs branch (e.g. master, develop, feature/&lt;FEATURE-NAME&gt;, release/&lt;VERSION-NUMBER&gt;)  
**SppProduction** = master| http://nuget-server.com/production|http://nuget-server.com/production/symbols  
**SppIntegration** = release/.+| http://nuget-server.com/integration  
**SppDevelopment** = .+| http://nuget-server.com/development  

This allows the source to be selected based on the branch name in git, etc.

#### **4.1.3 Staging names**
The staging names are prepended to the prerelease version to allow differentiating the stage of a package and ensures that NuGet clients will detect the latest prerelease in the following order.

**Local** => local  
**Development** => dev  
**Integration** => ci  
**Production** => prod (Not included in actual version)

The staging name can be used to change how NuGet clients sort prereleases.  
**Example:**  All prerelease use **pre**.  
**SppIntegration** = release/.+#**pre**=>|http://nuget-server.com/integration  
**SppDevelopment** = .+#**pre**=>|http://nuget-server.com/development  

### **4.3 Suggested versioning scheme**
**GitHub flow/Git flow**
| **Build** | Branch type     | Release     | Versioning                              | Release mode              |
| --------- | --------------- | ----------- | --------------------------------------- | ------------------------- |
| CI        | main            | stable      | &lt;Major.Minor.*&gt;                   | Push to Production NuGet  |
|           | release         | integration | &lt;Major.Minor.*&gt;u&lt;UTC&gt;-ci    | Push to Integration NuGet |
|           | feature/develop | developer   | &lt;Major.Minor.*&gt;u&lt;UTC&gt;-dev   | Push to Development NuGet |
|           | PR              | -           | &lt;Major.Minor.*&gt;u&lt;UTC&gt;-dev   | -                         |
| Local     | any             | prerelease  | &lt;Major.Minor.*&gt;u&lt;UTC&gt;-local | Push to local NuGet       |

**Trunk-based development**
| **Build** | Branch type | Release     | Versioning                              | Release mode              |
| --------- | ----------- | ----------- | --------------------------------------- | ------------------------- |
| CI        | release     | stable      | &lt;Major.Minor.*&gt;                   | Push to Production NuGet  |
|           | main        | integration | &lt;Major.Minor.*&gt;u&lt;UTC&gt;-ci    | Push to Integration NuGet |
|           | feature     | developer   | &lt;Major.Minor.*&gt;u&lt;UTC&gt;-dev   | Push to Development NuGet |
|           | PR          | -           | &lt;Major.Minor.*&gt;u&lt;UTC&gt;-dev   | -                         |
| Local     | any         | prerelease  | &lt;Major.Minor.*&gt;u&lt;UTC&gt;-local | Push to local NuGet       |

Packages for the three sources above are versioned differently:  
**SppProduction** = Stable - The version number defined in the **Version** MSBuild property *.  
**SppIntegration** = Prerelease - Adds the stage name **u&lt;UTC&gt;-ci** to the configured version number *.  
**SppDevelopment** = Prerelease - Adds the stage name **u&lt;UTC&gt;-dev** to the configured version number *.

*) The patch component  depends on the **SppVersioningMode** MSBuild property

## **5. Additional MSBuild info**
### **5.1 Additional MSBuild properties**
- **SppTimeoutInSeconds** = (default: **300**) sets the publish timeout in seconds
- **SppSkipDuplicate** = (default: **false**) instructs to skip duplicate packages 
- **SppNoServiceEndpoint** = (default: **false**) instructs not to append NuGet paths to publish url.
- **SppApiKey** = (default: **null**) specifies the NuGet api key (Fallback if not specified by source matcher)
- **SppSymbolApiKey** = (default: **null**) specifies the NuGet symbols api key
- **SppVersioningMode** = specifies the mode for versioning prerelease versions:
  - **AutomaticLatestPatch** = (default) ignores the patch component of the current version and sets it to the latest matching (Major and Minor) package patch version incremented by 1,
    or with **SppPatchStep** 10 or 100 to the next multiple of the step after it (see [3.9 Patch steps and hotfixes](#39-patch-steps-and-hotfixes)). It is the only mode that uses the patch step. 
    With **SppReleaseTagFormat**, the versions of the release tags and pending markers count as if there were packages of them, here and in **AutomaticLatestRevision**.
  - **AutomaticLatestRevision** = ignores the revision component of the current version and sets it to the latest matching (Major and Minor and Patch) package revision version incremented by 1. 
  - **IncrementPatchIfStableExistForPrerelease** = increments the patch part with 1, if the stable version already exists, on a feed or as a release tag or pending marker (**SppReleaseTagFormat**). A stable build keeps the version of the project, also when it is taken.
  - **AlwaysIncrementPatch** = increments the patch part with 1.
  - **NoChange** = does not change the version number.
- **SppPatchStep** = (default: **1**) The step of the ordinary patches of **AutomaticLatestPatch**: ```1```, ```10``` or ```100```. With 10, ordinary patches are 1.3.0, 1.3.10, 1.3.20, leaving 1.3.11 to 1.3.19 for hotfixes of 1.3.10.
  Any other value is a build error. See [3.9 Patch steps and hotfixes](#39-patch-steps-and-hotfixes).
- **SppHotfix** = (default: **empty**) Whether the version is a hotfix of the release tag base (its next patch): empty is as the stage says (detected from the release tags and pending markers, **SppReleaseTagFormat**, only on a hotfix branch: the ```Hotfix``` group of the stage pattern matched),
  ```auto``` detects it on any build, ```true``` or ```false``` decide it.
  ```true``` needs a **SppPatchStep** of 10 or 100 and a release tag base. Any other value is a build error. See [3.9 Patch steps and hotfixes](#39-patch-steps-and-hotfixes).
- **SppAllowLocalSource** = (default: **true**) specifies whether local source is allowed. Usefull for CI environments to disable local source if none of the stages where matched.
- **SppPrereleasePrefix** = (default: **null**) specifies the prefix to be used for prerelease packages.
- **SppPrereleasePostfix** = (default: **null**) specifies the postfix to be used for prerelease packages.
- **SppParameter** = (default: **empty**)
- **SppPublishLogFormat** = (default: **null**) specifies a format with which packages to be pushed can be logged. Multiple formats can be separated by |.
  - **{PackageId}** - The package id.
  - **{Version}** - The normalized package version
  - **{FullVersion}** - The full package version
  - **{VersionMajor}** - The full package version
  - **{VersionMinor}** - The full package version
  - **{VersionPatch}** - The full package version
  - **{VersionRevision}** - The full package version
  - **{VersionRelease}** - The package path
  - **{Stage}** - The selected stage
  - **{VersionStage}** - The version stage
  - **{Promotion}** - The build promotion (none or promoted)
  - **{PushSource}** - The selected push source
  - **{ApiKey}** - The api key
  - **{FeedSource}** - The selected feed source
  - **{SymbolsPath}** - The symbol package path
  - **{SymbolsPushSource}** - The selected symbol package source
  - **{SymbolsApiKey}** - The symbol api key
  - **{Metadata}** - The metadata
  - **{WorkingDirectory}** - The working directory
  - **{Parameter}** - The value of the SppParameter MSBuild property
  - **{DQ}** - Double quote
  - **{NL}** - Environment.NewLine
  - **{PackagePath}** - The package path

   Usefull for CI environments to extract information from the build. E.g. to set a build variable to the select push source and path for pushing packages from the CI environment only.

- **SppAppendPublishFileLogFormat** (default: **null**) similar to SppPublishLogFormat, but takes values in the format: **Format > filename.ext** and always appends. Multiple formats can be separated by |.  
  - Supports the same values as **SppPublishLogFormat**.  
  - Relative paths use the working directory  
  - The space between **Format** and **>** is ignored, to include spaces at the end, add additional ones.

- **SppLatestVersionSources** = (default: **null**) A pipe (|) separated list of sources to query to find the latest version.
- **SppAddNuGetOrgSourceToLatestVersionSources** = (default: **true**) Adds the NuGet.org to SppLatestVersionSources.
- **SppAddAllSourcesToLatestVersionSources** = (default: **true**) Adds all sources to lastest version sources.
- **SppLocalPackageStage** (default: **true**) Local builds will use the specified stage.
- **SppPrereleaseFormat** = (default: **null**) Sets the fallback prerelease format for prerelease source if not specified in the Source Matcher.
- **SppMetadata** = (default: **null**) The metadata.
- **SppMetadataFormat** = (default: **null**) The metadata format used to format the version metadata.
- **SppForceVersion** = (default: **null**) Forces the version to the specified value if not null.
- **SppDisable** = (default: **null**) Disables SPP completely.
- **SppWorkLocally** = (default: **false**) Enables package creation is set.
- **SppReleaseTagFormat** = (default: **empty**, off) The format of the git tags of the releases, e.g. ```v.{Version}```. When set, the highest stable tag merged into HEAD is the base of the version, the versions of all release tags are taken and the release notes can come from commit trailers, see [3.8 Release tags and release notes](#38-release-tags-and-release-notes).
  The format must contain **{Version}** once and no white space or glob characters (```*```, ```?```, ```[```, ```\```).
- **SppReleaseMarkerPrefix** = (default: **refs/versioneer/pending/**) With **SppReleaseTagFormat**, the prefix of the pending markers, the git references with which Versioneer reserves a version until its release is tagged, see [3.8 Release tags and release notes](#38-release-tags-and-release-notes).
  It must be the same as ```markerPrefix``` in ```versioneer.yml```: a folder below ```refs/``` that ends with ```/```, not in ```refs/tags/```, ```refs/heads/``` or ```refs/remotes/```, nor in ```refs/worktree/```, ```refs/bisect/``` or ```refs/rewritten/```, which belong to one work tree. Any other value is a build error.
- **SppGenerateReleaseNotes** = (default: **true**) With **SppReleaseTagFormat**, fills an empty **PackageReleaseNotes** from the release note trailers of the commits. Set to ```false``` to leave **PackageReleaseNotes** alone.
- **SppReleaseNotesFile** = (default: **null**) A file whose text becomes **PackageReleaseNotes** when the file exists and the project sets no **PackageReleaseNotes**, e.g. the output of ```spt release-notes```. A relative path is relative to the directory the build was started from.
- **SppReleaseNoteTrailer** = (default: **Release-Note**) The name of the commit message trailer that holds a release note (letters, digits and dashes). An invalid name gives a warning (a low-importance message when no notes are generated):
  the release tag base is still used, but no release notes are generated from the trailers. ```spt release-notes --project-file``` uses it as the default of ```--trailer```.

### **5.2 Build output**
The build also outputs MSBuild TaskItems:  
**SppPackages**
The items contains the following information:
- **ItemSpec** = The absolute package path
- **PackageSource** = is where the package was pushed to
- **Published** = indicates whether the package was published
- **IsSymbol** = indicates whether the package is a symbols package

## **6. Extensibility**
The combination of build output and disabling publication allows to override the publish functionality. By creating a MSBuild target, which runs after the **SppPublishNuGet** target and that consumes the **SppPackages** TaskItems, it is possible to create a custom way of publishing packages. This could be usefull for some CI setups where the build itself is not responsible for publishing packages, but rather to instruct the CI, which packages should be published and where.

## **7. Updating packages**
- Use the standard NuGet client

Performing package updates in large repositories can take a long time with the default NuGet client. As an alternative check out Sundew.Packaging.Tool:
- Sundew.Packaging.Tool (PackageReference only) - https://github.com/sundews/Sundew.Packaging

dotnet tool install -g Sundew.Packaging.Tool

## **8. Samples**
The projects listed at the link below use Sundew.Packaging.Publish to automate publishing packages for various stages and tag stable versions in git:  
https://github.com/sundews/builds

**GitHub flow workflow (Libraries and frameworks)**  
Also compatible with git flow for more manual control over the release process
https://github.com/sundews/Sundew.Generator/blob/main/.github/workflows/dotnet.yml

https://github.com/sundews/Sundew.CommandLine/blob/main/.github/workflows/dotnet.yml

**(Scaled) Trunk based development workflow (Applications)**
https://github.com/sundews/CommandlineBatcher/blob/main/.github/workflows/dotnet.yml

https://github.com/sundews/Sundew.Packaging/blob/main/.github/workflows/dotnet.yml

# **Sundew.Packaging.Tool**

## **1. Description**
* Stage a build: select the stage (sources, configuration and other properties) from source control parameters and compute the version (```stage-build```),
  or select the stage before restore without a version (```stage```) and compute the version in a later step (```version```), see [4. Stage and version as separate steps](#4-stage-and-version-as-separate-steps).
* Write the release notes of a build from the ```Release-Note:``` trailers of the commits and the release tags (```release-notes```), see [4.3 spt release-notes](#43-spt-release-notes).
* Alternative NuGet client for bulk updating NuGet packages in csproj, fsproj and vbproj projects (PackageReference only).
* Await NuGet package being published.
* Prune NuGet packages from a local source.

## **2. Install**
Sundew.Packaging.Tool uses multi targetted tool versioning, which means the versioning scheme follows the pattern {SupportedRuntime}.{Major}.{Minor}.{Patch}.
This means that the install can be fixed to a version of the tool running on a specific runtime version. .NET 3.1 (3), 6 and 7 are supported.
It is available on NuGet at:  https://www.nuget.org/packages/Sundew.Packaging.Tool
dotnet tool install Sundew.Packaging.Tool -g --version 7.8.*

## **3. Usage**

```
Help
 Verbs:
   stage-build/sb                   Stages a build
     -pf  | --project-file          | The project file                                                                                          | Required
     -s   | --stage                 | The stage used to match against the production, integration and development sources                       | Required
     Stage selection                                                                                                                            | Required
      -p  | --production            | The production stage used to determine the stable version.                                                | Default: [none]
                                      Format: Stage Regex =>[ #StagingName][ &PrereleaseVersionFormat] [ApiKey@]SourceUri[ {LatestVersionUri} ]
                                      [ | [SymbolApiKey@]SymbolSourceUri][|[|PropertyName=PropertyValue]*]
      -i  | --integration           | The integration stage used to determine the prerelease version.                                           | Default: [none]
      -d  | --development           | The development stage  used to determine the prerelease version.                                          | Default: [none]
      -n  | --no-stage              | The fallback stage and properties if no stage is matched.                                                 | Default: [none]
                                      [#StagingName|][PropertyName=PropertyValue]*
     -bpi | --build-promotion-input | The input used to determine if build should be promoted to production stage.                              | Default: [none]
                                      Use <filename to match against the content of a file.
     -bpr | --build-promotion-regex | The regex to match against the build-promotion-input.                                                     | Default: [none]
     -wd  | --directory             | The working directory or file used to determine the base version.                                         | Default: [none]
     -c   | --configuration         | The configuration used to evaluate the project file.                                                      | Default: [none]
     -pp  | --prerelease-prefix     | The prerelease prefix.                                                                                    | Default: [none]
     -ps  | --prerelease-postfix    | The prerelease postfix.                                                                                   | Default: [none]
          | --prerelease-format     | The prerelease format.                                                                                    | Default: [none]
     -m   | --metadata              | The version metadata.                                                                                     | Default: [none]
     -vm  | --versioning-mode       | The versioning mode: [a]utomatic-latest-patch, [automatic]-latest-revision,                               | Default: automatic-latest-patch
                                      [i]ncrement-patch-if-stable-exist-for-prerelease, [always]-increment-patch, [n]o-change
          | --patch-step            | The patch step of automatic-latest-patch: 1, 10 or 100 (10 gives 1.3.0, 1.3.10, 1.3.20)                   | Default: The SppPatchStep property of the project, else 1
     -vf  | --version-format        | The version format                                                                                        | Default: [none]
     -fv  | --force-version         | Forces the version to the specified value                                                                 | Default: [none]
     -fe  | --file-encoding         | The name of the encoding e.g. utf-8, utf-16/unicode.                                                      | Default: [none]
     -o   | --output-formats        | A list of formats that will be logged to stdout.                                                          | Default: [none]
                                      Use redirection format (>[filename]|output-format) to output to a file.
     -of  | --output-file           | The file path to be used for output formats that specifies empty redirection >|                           | Default: [none]
   stage/s                          Selects the stage of a build without computing a version
     -s   | --stage                 | The stage used to match against the production, integration and development sources                       | Required
     Stage selection                                                                                                                            | Required
      -p  | --production            | The production stage used to determine the stable version.                                                | Default: [none]
                                      Format: Stage Regex =>[ #StagingName][ &PrereleaseVersionFormat] [ApiKey@]SourceUri[ {LatestVersionUri} ]
                                      [ | [SymbolApiKey@]SymbolSourceUri][|[|PropertyName=PropertyValue]*]
      -i  | --integration           | The integration stage used to determine the prerelease version.                                           | Default: [none]
      -d  | --development           | The development stage  used to determine the prerelease version.                                          | Default: [none]
      -n  | --no-stage              | The fallback stage and properties if no stage is matched.                                                 | Default: [none]
                                      [#StagingName|][PropertyName=PropertyValue]*
     -bpi | --build-promotion-input | The input used to determine if build should be promoted to production stage.                              | Default: [none]
                                      Use <filename to match against the content of a file.
     -bpr | --build-promotion-regex | The regex to match against the build-promotion-input.                                                     | Default: [none]
     -wd  | --directory             | The working directory, used to load the NuGet settings and as {WorkingDirectory}                          | Default: Current directory
     -sf  | --stage-file            | The path of the stage file to write for the version step (no file is written without it)                  | Default: [none]
     -fe  | --file-encoding         | The name of the encoding e.g. utf-8, utf-16/unicode.                                                      | Default: [none]
     -o   | --output-formats        | A list of formats that will be logged to stdout.                                                          | Default: [none]
                                      Use redirection format (>[filename]|output-format) to output to a file.
     -of  | --output-file           | The file path to be used for output formats that specifies empty redirection >|                           | Default: [none]
   version/v                        Computes the version of a build from the stage file written by the stage verb
     -pf  | --project-file          | The project file                                                                                          | Required
     -sf  | --stage-file            | The stage file written by the stage verb                                                                  | Required
     -b   | --bump                  | The bump: none, patch, minor or major (e.g. from sva --projects); empty is none                           | Default: none
          | --base                  | The last release the bump applies to (e.g. 18.0.3); empty: the highest tag or marker, else none           | Default: [none]
          | --tag-format            | The release tag format (e.g. v.{Version}), which gives the base when --base is empty                      | Default: The SppReleaseTagFormat property of the project
          | --marker-prefix         | The prefix of Versioneer's pending markers, whose versions count as taken like those of the tags          | Default: The SppReleaseMarkerPrefix property of the project, else refs/versioneer/pending/
          | --patch-step            | The patch step of automatic-latest-patch: 1, 10 or 100 (10 gives 1.3.0, 1.3.10, 1.3.20)                   | Default: The SppPatchStep property of the project, else 1
          | --hotfix                | true: a hotfix of the base, false: an ordinary version, auto: detect; empty: detect on a hotfix branch    | Default: The SppHotfix property of the project, else empty
          | --prerelease-format     | The prerelease format.                                                                                    | Default: [Prefix-]u{DateTime}-{Stage}[-Postfix]
     -pp  | --prerelease-prefix     | The prerelease prefix, overriding the prefix of the stage file when not empty.                            | Default: [none]
     -ps  | --prerelease-postfix    | The prerelease postfix, overriding the postfix of the stage file when not empty.                          | Default: [none]
     -m   | --metadata              | The version metadata.                                                                                     | Default: [none]
     -vm  | --versioning-mode       | The versioning mode: [a]utomatic-latest-patch, [automatic]-latest-revision,                               | Default: automatic-latest-patch
                                      [i]ncrement-patch-if-stable-exist-for-prerelease, [always]-increment-patch, [n]o-change
     -vf  | --version-format        | The version format                                                                                        | Default: [none]
     -fv  | --force-version         | Forces the version to the specified value                                                                 | Default: [none]
     -c   | --configuration         | The configuration used to evaluate the project file.                                                      | Default: The Configuration property of the stage file, else Debug
     -wd  | --directory             | The working directory, used to load the NuGet settings and as {WorkingDirectory}                          | Default: The directory of the project file
     -fe  | --file-encoding         | The name of the encoding e.g. utf-8, utf-16/unicode.                                                      | Default: [none]
     -o   | --output-formats        | A list of formats that will be logged to stdout.                                                          | Default: [none]
                                      Use redirection format (>[filename]|output-format) to output to a file.
     -of  | --output-file           | The file path to be used for output formats that specifies empty redirection >|                           | Default: [none]
   release-notes/rn                 Writes release notes from commit trailers, one line per Major.Minor of the release that shipped them
     -pf  | --project-file          | The project file, whose SppReleaseTagFormat and SppReleaseNoteTrailer properties are the defaults         | Default: [none]
     -wd  | --directory             | A directory in the git repository                                                                         | Default: The directory of the project file, else the current directory
          | --tag-format            | The release tag format                                                                                    | Default: The SppReleaseTagFormat property of the project, else v.{Version}
          | --version               | The version being built; its Major.Minor labels the notes that no release contains yet                    | Default: The next patch after the highest release tag or pending marker
          | --output                | The file to write the release notes to                                                                    | Default: stdout
          | --trailer               | The name of the commit message trailer that holds a release note                                          | Default: The SppReleaseNoteTrailer property of the project, else Release-Note
          | --marker-prefix         | The prefix of Versioneer's pending markers, which only affect the label without --version                 | Default: The SppReleaseMarkerPrefix property of the project, else refs/versioneer/pending/
   push                             Pushes the specified package(s) to a source
     -s   | --source                | The source used to push packages.                                                                         | Required
     -k   | --api-key               | The api key to be used for the push.                                                                      | Required
     -ss  | --symbol-source         | The source used to push symbol packages.                                                                  | Default: [none]
     -sk  | --symbol-api-key        | The symbols api key used to push symbols.                                                                 | Default: [none]
     -t   | --timeout               | Timeout for pushing to a source (seconds).                                                                | Default: 300
     -r   | --retries               | The number of retries to push the package in case of a failure.                                           | Default: 0
     -n   | --no-symbols            | If set no symbols will be pushed.
     -sd  | --skip-duplicate        | If a package already exists, skip it.
     <packages>                     | The packages to push (supports wildcards *).                                                              | Required
   update/u                         Update package references
     -id  | --package-ids           | The package(s) to update. (* Wildcards supported)                                                         | Default: *
                                      Format: Id[.Version] or "Id[ Version]" (Pinning version is optional)
     -p   | --projects              | The project(s) to update (* Wildcards supported)                                                          | Default: *
     -s   | --source                | The source or source name to search for packages ("All" supported)                                        | Default: NuGet.config: All
          | --version               | The NuGet package version (* Wildcards supported).                                                        | Default: Latest version
     -d   | --root-directory        | The directory to search for projects                                                                      | Default: Current directory
     -pr  | --prerelease            | Allow updating to latest prerelease version
     -v   | --verbose               | Verbose
     -l   | --local                 | Forces the source to "Local-SPP"
     -sr  | --skip-restore          | Skips a dotnet restore command after package update.
   await/a                          Awaits the specified package to be published
     -s   | --source                | The source or source name to await publish                                                                | Default: NuGet.config: defaultPushSource
     -d   | --root-directory        | The directory to search for projects                                                                      | Default: Current directory
     -t   | --timeout               | The wait timeout in seconds                                                                               | Default: 1800
     -v   | --verbose               | Verbose
     <package-id>                   | Specifies the package id and optionally the version                                                       | Required
                                      Format: <PackageId>[.<Version>].
                                      If the version is not provided, it must be specified by the version value
     <version>                      | Specifies the NuGet Package version                                                                       | Default: [none]
   prune/p                          Prunes the matching packages for a local source
     all                            Prune the specified local source for all packages
       -p | --package-ids           | The packages to prune (* Wildcards supported)                                                             | Default: *
       -s | --source                | Local source or source name to search for packages                                                        | Default: Local-SPP
       -v | --verbose               | Verbose
   delete/d                         Delete files
     -d   | --root-directory        | The directory to search for projects                                                                      | Default: Current directory
     -r   | --recursive             | Specifies whether to recurse into subdirectories.
     -v   | --verbose               | Verbose
     <files>                        | The files to be deleted                                                                                   | Required
```

## **3. Examples**
Open Package Manager Console in Visual Studio or a similar command line.
Stage Build
1. https://github.com/sundews/Sundew.Packaging/blob/main/.github/workflows/dotnet.yml  

Stage and version
1. ```spt stage -s refs/heads/feature/login -d "refs/heads/feature/(?<Postfix>.+) => https://dev.example/nuget" -n "Configuration=Release" --stage-file artifacts/stage.json``` - Selects the development stage and writes the stage file.
2. ```spt version -pf Source/MyPackage/MyPackage.csproj --stage-file artifacts/stage.json --bump minor --base 18.0.3 -o "{FullVersion}"``` - Prints e.g. 18.1.0-u20261214-102030-dev-login.
3. ```spt release-notes -pf Source/MyPackage/MyPackage.csproj --version 18.1.0 --output release-notes.md``` - Writes the release notes of the ```Release-Note:``` commit trailers, e.g. ```18.1 - MultiLock```.

Update
1. ```spt update``` - Update all packages in all projects to the latest stable version.
2. ```spt u -id Serilog*``` - Updates all Serilog packages to the latest stable version for all projects (That reference Serilog)
3. ```spt u -id TransparentMoq -pr -l``` - Updates TransparentMoq to the latest prerelease from the "Local-Sundew" source (Useful together with Sundew.Packaging.Publish for local development).

Await
1. ```spt await TransparentMoq.4.16.2``` - Awaits TransparentMoq.4.0.0 to be published to the default push source.
2. ```spt a -s MySource TransparentMoq.4.16.2``` - Awaits TransparentMoq.4.0.0 to be published to the source named MySource.
3. ```spt a -t 60 TransparentMoq.4.16.2``` - Awaits TransparentMoq.4.0.0 to be published to the default push source, but times out after one minute.
4. ```spt``` used with Sundew.Packaging.Publish to ensure that another stable build does not run until packages are published https://github.com/sundews/Sundew.Generator/blob/main/.github/workflows/dotnet.yml

Prune
1. ```spt prune all``` - Prunes the all packages in the default local source.
2. ```spt p all -p Serilog* -s MySource``` - Prunes all packages starting with Serilog from the source named MySource.
3. ```spt p all -p TransparentMoq``` - Prunes all TransparentMoq packages from the default local source.

## **4. Stage and version as separate steps**
```stage-build``` selects the stage and computes the version in one step. A restore that needs the feeds of the stage (e.g. ```{DevFeedSource}```) has to run after it,
while a version step that needs restored projects (e.g. ```sva --projects``` of Sundew.ChangeAnalysis, which predicts the bump) has to run after the restore.
```spt stage``` therefore only selects the stage, and ```spt version``` (or ```vnr prepare``` and ```vnr conclude``` with Versioneer) computes the version from the stage file it wrote:

checkout (fetch-depth 0) -> ```spt stage``` -> restore with the feeds of the stage -> ```vnr prepare``` (the release base, under a lease) -> ```sva --projects --base sources``` (none, patch, minor or major) -> ```vnr conclude``` (or ```spt version``` for the stage ```none``` and without Versioneer)
-> ```spt release-notes``` -> one ```dotnet build -p:SppForceVersion=<fullVersion> -p:SppReleaseNotesFile=release-notes.md``` -> test -> ```spt push``` -> ```gh release create v.<version> --notes-file release-notes.md``` (creates the tag at the built commit)

```stage-build``` still does both in one step.

When a feed that is needed for the version cannot be reached, ```stage-build``` and ```version``` stop with a non-zero exit code and give no version, because without the versions of that feed it could be too low (e.g. one that is already released).
A feed that answers with one of these errors is set up wrongly. It is only a warning, and the version is determined without it: its address is a push address and no feed (400, 404 or 405: give the feed as **{LatestVersionUri}**, see [4.1](#41-staging-sources-with-stage-matchers)),
or it needs a login (401: ```spt``` reads the feeds without credentials). No feed is read with a valid ```--force-version``` or ```--version-format```, with the versioning modes **AlwaysIncrementPatch** and **NoChange**, and for a stable version with **IncrementPatchIfStableExistForPrerelease**.

### **4.1 spt stage**
* Takes the stage selection options of ```stage-build``` (```--stage```, ```--production```, ```--integration```, ```--development```, ```--no-stage```, ```--build-promotion-input```, ```--build-promotion-regex```),
  plus ```--directory``` (default: the current directory), ```--stage-file``` and the output options (```--output-formats```, ```--output-file```, ```--file-encoding```).
  Note that ```stage-build``` defaults ```--directory``` (and so **{WorkingDirectory}**) to the directory of the project file, while ```spt stage``` has no project file: pass ```--directory``` when a format uses **{WorkingDirectory}**, e.g. for ```PackageOutputPath```.
  The options that are about the version (```--project-file```, ```--configuration```, ```--prerelease-*```, ```--metadata```, ```--versioning-mode```, ```--version-format```, ```--force-version```) belong to the version step.
* Evaluates no project and writes nothing but the stage file and the output files: the NuGet settings are only read (no Local-SPP folder is created and no NuGet.Config is changed, unlike ```stage-build```).
* A prerelease format in a stage text (```&PrereleaseVersionFormat```) is not used; a message says so. Pass it to the version step with ```--prerelease-format```.
* Prints the selected stage, e.g. ```Selected stage: development (dev), Debug```, and ```Selected stage: production (prod), Release, on hotfix branch (stage production matched Hotfix)``` when the ```Hotfix``` group of the stage took part in the match (see [3.9](#39-patch-steps-and-hotfixes)).
* Output names:
  - **{Stage}**, **{VersionStage}**, **{BuildPromotion}** - As for ```stage-build```
  - **{IsStable}** - ```true``` when the stage builds a stable version (production, a promoted build, local-stable), otherwise ```false```
  - **{Prefix}**, **{Postfix}** - The prerelease prefix and postfix matched by the stage regex (the ```Prefix``` and ```Postfix``` groups)
  - **{FeedSource}**, **{PushSource}**, **{ApiKey}**, **{SymbolsPushSource}**, **{SymbolsApiKey}** - The sources and API keys of the stage
  - **{WorkingDirectory}** - The working directory
  - **{StageFile}** - The full path of the stage file, or empty without ```--stage-file```
  - **{DQ}**, **{NL}** - A double quote and a new line
  - **{PropertyName}** - Any property of the stage, e.g. ```{Configuration}```. As for ```stage-build```, a line with an unknown name is left out with a message, so a property that only some stages have can be used.
  
  A format that uses **{Version}**, **{FullVersion}**, **{VersionMajor}**, **{VersionMinor}**, **{VersionPatch}**, **{VersionRevision}**, **{VersionRelease}**, **{PackageId}** or **{Metadata}** is an error (non-zero exit code, nothing is written): use those in the version step.
* The stage file (written only with ```--stage-file```, its directory is created if needed) contains no API keys, so it can be kept as an artifact.
  ```hotfixBranch``` is ```true``` when the ```Hotfix``` group of the selected stage took part in the match; it is optional (```false``` when absent), so the schema stays 1:
  ```json
  {
    "schema": 1,
    "stage": "development",
    "versionStage": "dev",
    "buildPromotion": "none",
    "isStable": false,
    "hotfixBranch": false,
    "prefix": "",
    "postfix": "login/form",
    "feedSource": "https://www.myget.org/F/sundew-dev/api/v3/index.json",
    "additionalFeedSources": [ "https://api.nuget.org/v3/index.json" ],
    "pushSource": "https://www.myget.org/F/sundew-dev/api/v2/package",
    "symbolsPushSource": "https://www.myget.org/F/sundew-dev/api/v3/index.json",
    "properties": { "Configuration": "Debug", "DevFeedSource": " -s https://www.myget.org/F/sundew-dev/api/v3/index.json" }
  }
  ```

### **4.2 spt version**
* Required: ```--project-file``` and ```--stage-file```. The stage is taken from the file as it is; no stage is matched again.
* ```--bump``` ```none```, ```patch```, ```minor``` or ```major``` (any case, empty is ```none```) and ```--base```, the last release (e.g. the ```baseVersion``` of ```sva```, empty is none), decide the line:
  line = max(Major.Minor of the project, bump(base)), where ```major``` gives (M+1).0, ```minor``` gives M.(m+1) and ```patch``` or ```none``` gives M.m of the base. Without ```--base``` the bump applies to the version of the project.
  The versioning mode (```--versioning-mode```, default ```AutomaticLatestPatch```) then runs over that line exactly as in ```stage-build```, and ```--force-version``` wins.
  E.g. project 18.0, base 18.0.3 and 18.0.3 on the feed: ```none```/```patch``` gives 18.0.4, ```minor``` 18.1.0, ```major``` 19.0.0. Project 18.1 and ```minor``` from base 18.0.3 gives 18.1.0 (no double bump).
  With ```--base```, the version is above the base even when the feeds of the stage do not contain it (e.g. the stage ```none```, which only uses the local source): when the project version is lower,
  the versioning mode starts from the base with the next patch (```AlwaysIncrementPatch```: from the base, ```AutomaticLatestRevision```: from the base with the next revision).
  So project 18.0.0 with base 18.0.3 gives 18.0.4 (or 18.0.4-u...) in every mode, also when no feed has 18.0.3.
* ```--tag-format``` (default: the **SppReleaseTagFormat** property of the project): when ```--base``` is empty and a format is known, the base is the highest stable release tag or pending marker merged into HEAD, found as in Sundew.Packaging.Publish (see [3.8](#38-release-tags-and-release-notes)),
  and the message says ```base: 18.0.5 from tag v.18.0.5``` or ```base: 18.0.6 from marker refs/versioneer/pending/v.18.0.6```. Without git, outside a repository, in a shallow clone or without a matching tag or marker there is no base, with a message.
  The versions of all release tags and pending markers are taken, also those that are not merged into HEAD and also without a base. ```--base``` still wins, and then no tags and markers are read.
  A base counts as a release of its line, as if a feed contained it: base 18.0.5 and a feed whose newest 18.0 version is 18.0.2 give 18.0.6.
* ```--marker-prefix``` (default: the **SppReleaseMarkerPrefix** property of the project, else ```refs/versioneer/pending/```): the prefix of the pending markers, the versions that Versioneer has reserved for releases that are not tagged yet (see [3.8](#38-release-tags-and-release-notes)).
  Don't run ```spt version``` for a build whose version ```vnr conclude``` gives: the marker of that build then counts as taken, and ```spt version``` gives the version after it.
* ```--patch-step``` (```1```, ```10``` or ```100```; default: the **SppPatchStep** property of the project, else 1) and ```--hotfix``` (```auto```, ```true```, ```false```, or empty for as the stage says; default: the **SppHotfix** property of the project, else empty)
  work as in Sundew.Packaging.Publish (see [3.9 Patch steps and hotfixes](#39-patch-steps-and-hotfixes)); a value given on the command line wins over the project.
  With step 10, base 18.0.10 gives 18.0.20 for ```none```/```patch``` (also when the stage has no feed), and a hotfix of base 18.0.10 gives 18.0.11 (a bump of ```patch``` or ```none``` is ignored; with ```minor``` or ```major``` a detected hotfix is refused in a stable stage, unless ```--hotfix false```, and becomes an ordinary version of the new line in a prerelease stage, and ```--hotfix true``` is refused).
  Empty detects a hotfix only when the stage file says ```"hotfixBranch": true```; ```spt version``` matches no stage itself.
  A hotfix is detected only for a base from the release tags or pending markers; with ```--base```, pass ```--hotfix true```, and only the feeds are checked for a version in the room (no tags and markers are read).
  ```spt stage-build``` takes ```--patch-step``` too (default: the **SppPatchStep** property of the project), but it has no base and so no hotfixes.
* ```--prerelease-format``` (default ```[Prefix-]u{DateTime}-{Stage}[-Postfix]```), ```--prerelease-prefix``` and ```--prerelease-postfix``` (override the prefix and postfix of the file; an empty value counts as not given), ```--metadata```, ```--version-format```,
  ```--configuration``` (the configuration used to evaluate the project; default: the ```Configuration``` property of the stage file, else Debug), ```--directory``` (default: the directory of the project file) and the output options.
* The prefix and postfix are made valid in a version: characters other than letters, digits, ```-``` and ```.``` become ```-```, so the postfix ```login/form``` gives ```login-form```, also in a custom ```--prerelease-format```
  (```stage-build``` only does this for its default format).
* Output names: all names of ```stage-build``` (```{Version}```, ```{FullVersion}```, the version parts, ```{PackageId}```, ```{Stage}```, the properties of the stage, ...) plus **{Bump}** (```none```, ```patch```, ```minor``` or ```major```), **{Base}** (the base version, or empty) and **{Hotfix}** (```true``` when the version is a hotfix of the base, else ```false```).
  The stage file has no API keys, so **{ApiKey}** and **{SymbolsApiKey}** are only available from ```spt stage```.
* The exit code is non-zero when no version could be computed: an unreadable stage file, a stage file with another schema, an unknown bump, a base that is not a version, a project version that cannot be parsed, a stage whose feed or push source is disabled (```-```),
  an invalid ```--patch-step```, ```--hotfix``` or ```--marker-prefix```, or a refused hotfix (its room is taken or full, ```--hotfix true``` with step 1, without a base, with a minor or major bump or a version format, or a hotfix detected in a stable stage that moves to a newer line), or a feed of the stage that cannot be reached.

### **4.3 spt release-notes**
* Writes the release notes of the ```Release-Note:``` trailers of the commits in the history of HEAD, as Sundew.Packaging.Publish makes them with **SppReleaseTagFormat** (see [3.8](#38-release-tags-and-release-notes)): one line per Major.Minor, newest first, ```M.m - note, note```,
  each note under the lowest stable release tag that contains its commit, and the notes that no release contains first, labelled with the line of ```--version```.
  A pending marker of Versioneer is not a release: in the run of a stable release, whose own marker is at HEAD, the notes still start after the last release tag.
* ```--project-file``` and/or ```--directory``` (a directory in the repository; default: the directory of the project file, else the current directory), ```--tag-format``` (default: the **SppReleaseTagFormat** property of the project, else ```v.{Version}```),
  ```--version``` (the version being built; without it the notes that no release contains are labelled with the line of the next patch after the highest tag or pending marker, or of the project version when there is none), ```--output``` (default: stdout) and ```--trailer``` (default: the **SppReleaseNoteTrailer** property of the project, else ```Release-Note```).
  ```--marker-prefix``` (default: the **SppReleaseMarkerPrefix** property of the project, else ```refs/versioneer/pending/```) is only used without ```--version```, since the markers only affect that label.
* Runs one ```git log``` (well under a second on a repository with 150 tags). Exits with 0 and an empty output (an empty file with ```--output```) when there are no notes, and non-zero outside a repository, when git fails, in a shallow clone (the notes need the full history and the tags) or for an invalid argument.
* Pass at least one option: Sundew.CommandLine 10.0.19 does not recognize a verb given alone.
* E.g. ```spt release-notes --project-file Source/MyPackage/MyPackage.csproj --version 18.1.0 --output release-notes.md```:
  ```
  18.1 - MultiLock, .NET 11 support
  18.0 - Weak event concept
  ```

### **4.4 GitHub Actions example**
This example shows ```vnr``` from before it kept the versions as release tags and pending markers in the repository; the README of Versioneer has the current pipeline.

Based on the workflow of [Sundew.Base](https://github.com/sundews/Sundew.Base/blob/main/.github/workflows/dotnet.yml), with Versioneer (```vnr```) allocating the version and the release notes from commit trailers.
The job needs ```permissions: { contents: write, id-token: write }```: ```id-token``` for the lease of ```vnr```, ```contents``` for ```gh release create```.
```yaml
    steps:
    - name: Checkout
      uses: actions/checkout@v7
      with:
        fetch-depth: 0
    - name: Setup .NET
      uses: actions/setup-dotnet@v6
      with:
        dotnet-version: |
            11.x.x
            10.x.x
    - name: Build setup
      id: build-setup
      run: >
        dotnet tool update Sundew.Packaging.Tool -g

        dotnet tool update Sundew.ChangeAnalysis.Versioning.Tool -g

        dotnet tool update Versioneer.Tool -g

        dotnet tool update CommandlineBatcher -g --version 10.6.*

        git rev-parse --short=10 HEAD | cb -c ">> $GITHUB_OUTPUT|git-hash={0}{NL}" --batches-stdin

        git log -1 --pretty=%B > git_commit_message.txt
    - name: Stage
      id: stage
      run: >
        spt stage
        --production  "refs/(heads/release/.+|tags/release|heads/(?<Hotfix>hotfix/.+))       => ${{ env.source }}|${{ env.source }}||Configuration=Release"
        --integration "refs/heads/(?:master|main).*                                          => ${{ env.source }}|${{ env.source }}||Configuration=Debug|DevFeedSource= -s ${{ env.dev-source-latest-version }}"
        --development "refs/heads/(?:develop.*|feature/(?<Postfix>.+)|bugfix/(?<Postfix>.+)) => ${{ secrets.SPP_DEVELOPMENT_API_KEY }}@${{ env.dev-source }} {${{ env.dev-source-latest-version }}}|${{ secrets.SPP_DEVELOPMENT_API_KEY }}@${{ env.dev-symbols-source }}||Configuration=Debug|DevFeedSource= -s ${{ env.dev-source-latest-version }}"
        --no-stage "Configuration=Release"
        --stage "${{ github.ref }}"
        --build-promotion-input "< git_commit_message.txt"
        --build-promotion-regex "=>\s*release"
        --directory "${{ env.versioningProjectDir }}"
        --stage-file "${{ runner.temp }}/stage.json"
        --output-formats ">|stage={Stage}{NL}" ">|isStable={IsStable}{NL}" ">|buildConfiguration={Configuration}{NL}" ">|nuGetPackagesPath={WorkingDirectory}/NuGet{NL}"
        ">|dev-package-source-if-set={DevFeedSource}{NL}" ">|feedSource={FeedSource}{NL}" ">|pushSource={PushSource}{NL}" ">|apiKey={ApiKey}{NL}"
        ">|symbolsPushSource={SymbolsPushSource}{NL}" ">|symbolsApiKey={SymbolsApiKey}{NL}" ">|buildPromotion={BuildPromotion}{NL}" ">|stageFile={StageFile}{NL}"
        --output-file $GITHUB_OUTPUT
    - name: 'Remove release tag'
      if: ${{ steps.stage.outputs.stage == 'production' && steps.stage.outputs.buildPromotion != 'promoted' && !startsWith(github.ref, 'refs/heads/hotfix/') }}
      run: git push --delete ${{ env.repository }} ${{ github.ref }}
    - name: Restore
      run: dotnet restore ${{ env.solutionPath }} --verbosity normal -s ${{ env.source }}${{ steps.stage.outputs.dev-package-source-if-set }}
    - name: Prepare version
      id: prepare
      if: ${{ steps.stage.outputs.stage != 'none' }}
      run: >
        vnr prepare --stage-file "${{ steps.stage.outputs.stageFile }}"
        -o ">|lease={Lease}{NL}" ">|baseVersion={BaseVersion}{NL}" ">|baseCommit={BaseCommit}{NL}"
        --output-file $GITHUB_OUTPUT
    - name: Version analysis
      id: version-analysis
      if: ${{ steps.prepare.outputs.baseCommit != '' }}
      run: |
        sva --projects ${{ env.solutionPath }} --result prediction.json --since commit:${{ steps.prepare.outputs.baseCommit }} --base-version ${{ steps.prepare.outputs.baseVersion }} --base sources
        echo "bump=$(jq -r '.bump // "none"' prediction.json)" >> $GITHUB_OUTPUT
    - name: Version
      id: version
      if: ${{ always() && steps.stage.outputs.stage != 'none' }}
      run: >
        vnr conclude --stage-file "${{ steps.stage.outputs.stageFile }}" --lease "${{ steps.prepare.outputs.lease }}"
        --bump "${{ steps.version-analysis.outputs.bump }}"
        --job-status "${{ job.status }}"
        --force-version '"${{ secrets.SPP_FORCE_VERSION_IF_SET }}"'
        -o ">|version={Version}{NL}" ">|fullVersion={FullVersion}{NL}"
        --output-file $GITHUB_OUTPUT
    - name: Local version
      id: local-version
      if: ${{ steps.stage.outputs.stage == 'none' }}
      run: >
        spt version --project-file "${{ env.versioningProjectPath }}" --stage-file "${{ steps.stage.outputs.stageFile }}"
        -o ">|version={Version}{NL}" ">|fullVersion={FullVersion}{NL}" --output-file $GITHUB_OUTPUT
    - name: Release notes
      if: ${{ steps.version.outputs.version != '' }}
      run: spt release-notes --project-file "${{ env.versioningProjectPath }}" --version "${{ steps.version.outputs.version }}" --output release-notes.md
    - name: Build
      run: >
        dotnet build ${{ env.solutionPath }} --verbosity normal --configuration ${{ steps.stage.outputs.buildConfiguration }} --no-restore
        -p:"ContinuousIntegrationBuild=true"
        -p:"SppForceVersion=${{ steps.version.outputs.fullVersion || steps.local-version.outputs.fullVersion }}"
        -p:"SppReleaseNotesFile=release-notes.md"
        '-p:"SppAppendPublishFileLogFormats={PackageId}={DQ}{PackagePath}{DQ}={Version}{NL} > ${{ env.packages-to-push }}"'
        -p:GeneratePackageOnBuild=true
        -p:"PackageOutputPath=${{ steps.stage.outputs.nuGetPackagesPath }}"
    - name: Test
      working-directory: ${{ env.solutionDir }}
      run: dotnet test --solution ${{ env.solutionFileName }} --verbosity normal --configuration ${{ steps.stage.outputs.buildConfiguration }} --no-build
    - name: 'NuGet login'
      if: ${{ steps.stage.outputs.stage == 'production' || steps.stage.outputs.stage == 'integration' }}
      uses: NuGet/login@v1
      id: nuget-login
      with:
        user: ${{ secrets.NUGET_USER }}
    - name: 'Publish package(s)'
      if: ${{ steps.stage.outputs.stage != 'none' }}
      run: cb -c "spt|push -s ${{ steps.stage.outputs.pushSource }} -k ${{ steps.nuget-login.outputs.NUGET_API_KEY || steps.stage.outputs.apiKey }} -ss ${{ steps.stage.outputs.symbolsPushSource }} -sk ${{ steps.nuget-login.outputs.NUGET_API_KEY || steps.stage.outputs.symbolsApiKey }} --retries 10 {1}" -bs NewLine -bvs '=' -bf ${{ env.source-packages-to-push }}
    - name: 'GitHub release'
      if: ${{ steps.stage.outputs.isStable == 'true' }}
      env:
        GH_TOKEN: ${{ github.token }}
      run: gh release create "v.${{ steps.version.outputs.version }}" --target "${{ github.sha }}" --notes-file release-notes.md
```
* ```env.versioningProjectDir``` (e.g. ```./Source/Sundew.Base```) is the directory of ```versioningProjectPath```: ```stage-build``` used the directory of the project file as **{WorkingDirectory}**, so ```--directory``` keeps ```nuGetPackagesPath``` (and the NuGet.Config that is read) where it was.
* The API keys come from ```spt stage```, the version from ```vnr conclude``` (or ```spt version``` for the stage ```none```, builds that are not published).
* ```vnr prepare``` takes a lease on the package for a stable stage (the next stable build of the package waits for it), finds the release base (the highest stable version recorded with a commit in the history of HEAD) and outputs its version and commit;
  on a prerelease stage it outputs the lease ```none``` and no base. ```sva``` compares HEAD with the sources of that commit (```--base sources```, no package of the base is needed), and ```vnr conclude``` applies the bump to exactly that base and ends the lease.
  It runs ```always()```, so a failed or cancelled job releases the lease and allocates nothing. See the Versioneer README for the lease, the job status and ```--force-version```.
* ```spt release-notes``` writes the notes of the ```Release-Note:``` trailers, with the notes not yet released under the line of the new version, and ```-p:SppReleaseNotesFile``` makes them the release notes of the packages (a project's own **PackageReleaseNotes** wins).
  The same file is the text of the GitHub release.
* ```gh release create``` creates the tag ```v.<version>``` at the built commit together with the release, so no separate tag step is needed. Such tags are what **SppReleaseTagFormat** ```v.{Version}``` reads in local builds,
  and what ```spt version``` (with **SppReleaseTagFormat** or ```--tag-format```) reads in the ```Local version``` step.
* Without Versioneer, drop ```Prepare version``` and ```Version```, run ```sva --projects ${{ env.solutionPath }} --result prediction.json``` and ```spt version --bump <bump>``` for every stage, and set **SppReleaseTagFormat** in the project (or pass ```--tag-format```):
  the base of ```spt version``` is then the highest ```v.*``` tag merged into HEAD.
* With a patch step (**SppPatchStep** 10 or 100, the same value as the package's step in Versioneer), a run from a hotfix branch is a hotfix of its base (the **{Hotfix}** output of ```vnr prepare``` and of ```spt version``` is ```true```).
  A hotfix branch is a branch that the ```Hotfix``` group of the stage pattern matches, here ```hotfix/...``` in ```--production```: ```spt stage``` writes it into the stage file as ```hotfixBranch```, which ```vnr``` and ```spt version``` read.
  Without the group no run is a hotfix (unless ```--hotfix auto``` or ```true```), so main is never taken for one, also after a release branch was squash-merged into it. The ```Remove release tag``` step skips ```hotfix/``` branches, which are kept for further hotfixes.
  A bump of ```none``` or ```patch``` is ignored and a ```minor``` or ```major``` bump is refused in a stable stage, so such a run can skip the analysis or run it with ```sva --max-bump patch``` to fail early when the hotfix holds more than a patch; see [3.9 Patch steps and hotfixes](#39-patch-steps-and-hotfixes).

# **PaketLocalUpdate**

## **1. Description**
If you are using paket as a NuGet Client, working with local packages are not supported for SDK-style projects.
PaketLocalUpdate (plu) works around this limitation allowing you to work with local packages through the following steps:

1. Temporarily updates your paket.dependencies file:
2. Adds the specified local source (Default the NuGet configured Local-SPP)
3. Marks the specified packages as prerelease
4. Runs a paket update
5. Reverts paket.dependencies file

Attention! Do not commit your paket.lock file with local dependencies!

## **2. Install**
PaketLocalUpdate uses multi targetted tool versioning, which means the versioning scheme follows the pattern {SupportedRuntime}.{Major}.{Minor}.{Patch}.
This means that the install can be fixed to a version of the tool running on a specific runtime version. .NET 3.1, 6 and 7 are supported.
It is available on NuGet at: https://www.nuget.org/packages/PaketLocalUpdate
dotnet tool install PaketLocalUpdate -g --version 7.4.*

## **3. Usage**
```
Help
 Arguments:      Update and restore local packages without paket.local files
  -s | --source  | The local source or its name to be temporarily added to search for packages | Default: Local-SPP
  -g | --group   | The group name                                                              | Default: Main
  -V | --version | The version constraint                                                      | Default: [none]
  -f | --filter  | Specifies whether the package id should be treated as a regex
  -v | --verbose | Enable verbose logging
  <package-id>   | Package id or pattern                                                       | Default: *
```