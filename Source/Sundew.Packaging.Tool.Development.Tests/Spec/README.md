# Test cases shared with Versioneer

[Versioneer](https://github.com/sundews/versioneer) has its own copy of the versioning logic, since `vnr` is compiled with
Native AOT and SPP runs as an MSBuild task. These files keep the two copies in agreement. They are copies of the files in
Versioneer's `Source/Versioneer.Development.Testing/Spec`, where its README describes the format: **don't edit them here**.

| File | Made | Run here by |
|---|---|---|
| `test-vectors.json` | Generated from `PackageVersioner` in this repository | `PackageVersionerVectorTests`: with the known versions on the feed, and with the known versions only as release tags |
| `bump-vectors.json` | Written by hand for Versioneer's release numbering | `VersionFacadeBumpVectorTests`, through `spt version` |

SPP has no calendar schemes, so it skips those cases. The few other cases where SPP is meant to differ are listed in
`VersionFacadeBumpVectorTests.Differences`, with the reason and what SPP does instead.

## When a test fails

- **`PackageVersionerVectorTests`**: SPP versions differently than before. If that is wanted, regenerate the file in
  Versioneer (its README has the command), make Versioneer's tests pass, and copy the file here.
- **`VersionFacadeBumpVectorTests`**: SPP and Versioneer number the same history differently. Fix the wrong one, or add
  the case to `Differences` with the reason.

With both repositories side by side, copy the files from `Source` with:

```powershell
Copy-Item ../../versioneer/Source/Versioneer.Development.Testing/Spec/*-vectors.json Sundew.Packaging.Tool.Development.Tests/Spec
```
