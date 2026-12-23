# Releasing a new version

This guide is for maintainers. It describes how to publish a new version of the Virtual Agents Framework.

## How the parts fit together

- **Branches:** Development happens on `develop`. A push to `master` starts the CI job, which copies `Assets/Virtual Agents Framework` to the `upm` branch.
- **Samples:** Samples have to be in a `Samples~` folder in the published package, so that Unity only imports them on request. During development the folder is called `Samples`. The menu entries `Virtual Agents Framework > Prepare for release` and `Prepare for development` rename it.
- **OpenUPM:** The package is registered with `trackingMode: githubRelease`. OpenUPM publishes the signed `.tgz` that is attached to the GitHub release, not the content of the tag. **A release without the `.tgz` doesn't reach OpenUPM.**
- **Generated files:** `Templates/setVersion.sh` overwrites the READMEs, changelogs, `package.json`, `Documentation/index.md` and the package documentation. Always edit the files in `Templates`, not the generated ones.

The examples use version `1.5.0`.

## 1. Before the release

1. Merge all pull requests for the release into `develop`.
2. Check that `Templates/CHANGELOG.md` is complete, including breaking changes.
3. Test the package on the minimum Unity version given in `package.json`: import it into an empty URP project, import all samples and play each one. Check the console for errors.
   - The package needs a `Samples~` folder for this, so use a copy of it in the ignored `Releases` folder, rename `Samples` to `Samples~` there and delete `Samples.meta`.
   - Add the scoped registry `https://package.openupm.com` with the scope `com.i5.toolkit.core` to the test project. Then use `Install package from disk` in the Package Manager.
   - The PlayMode tests can't run in such a project because they use the paths of the development project.

## 2. Set the version

1. Set the release date in `Templates/CHANGELOG.md`, e.g. `## 1.5.0 (2026-12-23)`.
2. Check that nobody edited the generated files directly. Running the script with the **current** version must not change anything except for changelog entries that are still missing in the root folder:
   ```
   cd Templates
   bash setVersion.sh 1.4.0
   git diff
   ```
3. Run it with the new version and commit the result on `develop`:
   ```
   bash setVersion.sh 1.5.0
   ```

## 3. Pack the samples

1. Run the EditMode tests in the Test Runner. `Prepare for release` only runs the PlayMode tests.
2. Select `Virtual Agents Framework > Prepare for release` and run the tests. The samples are only packed if all tests pass.
3. Commit the result. It should only contain:
   - the samples, moved from `Samples` to `Samples~`
   - the deleted `Samples.meta`
   - the define `SAMPLES_PACKAGED` in `ProjectSettings.asset`. Check that `bundleVersion` still is the new version.

## 4. Update `master` and `upm`

**Never push `master` while the samples are unpacked.** The CI job would publish the package without `Samples~`.

1. Push `develop`, merge it into `master` and push `master`.
2. Wait until the CI job has succeeded.
3. Check the version on the `upm` branch:
   ```
   git fetch origin
   git show origin/upm:package.json
   ```

## 5. Create the signed package

Unity can only sign packages that the Package Manager lists as "Custom" or "Local". In the development project the package is a normal folder in `Assets`, so `Export As UPM Package` is greyed out there.

1. Create a clean copy of the `upm` branch in the ignored `Releases` folder, e.g. in Git Bash:
   ```
   mkdir -p Releases/com.i5.virtualagents-1.5.0-clean
   git archive origin/upm | tar x -C Releases/com.i5.virtualagents-1.5.0-clean
   ```
   Don't export the folder in `Assets`. It can contain files that Git ignores, and they would end up in the package.
2. Sign in to Unity Hub with an account that belongs to the organization `RWTH-DBIS`.
3. In another Unity project (6000.3 or newer), select `Install package from disk` in the Package Manager and choose the `package.json` of the clean copy.
4. Select the package, click `Export`, choose `RWTH-DBIS` as the authoring organization and save it as `Releases/com.i5.virtualagents-1.5.0.tgz`.
5. Check the result. The archive must contain `package/.attestation.p7m` (the signature) and must not contain any `obj` folders:
   ```
   tar tzf Releases/com.i5.virtualagents-1.5.0.tgz | grep -E "attestation|/obj"
   ```
   Compared to the `upm` branch, only the signature, the repository information in `package.json` and updated import settings in `.meta` files should differ.
6. Remove the package from the other project again.

## 6. Publish the release on GitHub

Create a new release. The tag is created together with the release, so don't push it beforehand.

- **Tag:** `v1.5.0`, created on publish
- **Target:** `upm`, not `master`
- **Title:** `1.5.0 (2026-12-23)`
- **Text:** the section of this version from the changelog
- **File:** only the signed `.tgz`. Wait until the upload has finished before publishing.

Check later that the version appears on [OpenUPM](https://openupm.com/packages/com.i5.virtualagents/). If the `.tgz` was missing at first, OpenUPM keeps looking for it for about three days.

## 7. Unpack the samples

1. Switch back to `develop` and select `Virtual Agents Framework > Prepare for development`.
2. Commit the result. `Samples.meta` gets a new GUID, which is expected.

## 8. Documentation

The README links to the documentation of the new version, so publish it soon after the release.

1. Install or update [DocFX](https://dotnet.github.io/docfx/): `dotnet tool update -g docfx`. Version 2.66.0 or newer is required.
2. Delete the output of earlier builds: `_site`, `Documentation/api` and `Documentation/obj`. Otherwise pages of removed files are published again, and problems with the API documentation stay hidden.
3. Check that the Unity path under `references` in `Documentation/docfx.json` matches the installed Unity version, and open the project in Unity once so that `Library/ScriptAssemblies` is up to date. DocFX needs these assemblies to resolve the Unity types.
4. Build the documentation and look at it on http://localhost:8080:
   ```
   cd Documentation
   docfx docfx.json --serve
   ```
   There should be no `CS0246` warnings about unknown types. If there are, check the paths under `references`.
5. Check that the API documentation contains the classes that are new in this version.
6. On the `gh-pages` branch:
   - Copy the content of `_site` to a new folder `1.5.0`.
   - Replace the content of the folder `upm` with it.
   - Add the version with its most important changes to the list in `index.html`.
   - Set the version in `latestVersion.json`. Links to `/latest/` are redirected to it.

## Known pitfalls

- **Outdated API documentation:** Newer DocFX versions stop generating the API metadata if they can't resolve types, and then build the pages from old files in `Documentation/api`. This is why the API documentation of 1.4.0 is the one of 1.3.0. The option `allowCompilationErrors` in `docfx.json` prevents this.
- **Empty API documentation:** `No .NET API detected` means that `Documentation/filterConfig.yml` excludes everything. DocFX only includes a namespace if all of its parents are included, so `i5` and the global namespace need an include rule as well.
- **PlayMode tests that affect each other:** Tests of sample scenes have to unload their scene. Otherwise its NavMesh and objects stay loaded for the following tests. `TestAllSamples` does this in `UnloadSampleScene`.
- **Test callbacks:** Callbacks of the `TestRunnerApi` stay registered after a run. `PackageExporter` unregisters them, because otherwise any later successful test run would continue `Prepare for release`.
