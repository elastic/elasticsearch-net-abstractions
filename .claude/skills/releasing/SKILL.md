---
name: releasing
description: Use when asked to release, tag, or publish a new package version, or to look at what the next release will contain.
---

# Releasing elasticsearch-net-abstractions

A draft of the next release always exists: `release-drafter` rebuilds it on every push to `master` from the labels of the
merged pull requests (`.github/release-drafter.yml`), and `pr-labels` makes sure every pull request has one. So a
release is publishing the latest draft. Do not write notes, create tags or create releases by hand.

## Release

Publishing is irreversible (it pushes to nuget.org), so only do it when the user asks for a release.

1. Find the draft and show it to the user: its version and its notes.

   ```
   gh release list -R elastic/elasticsearch-net-abstractions --limit 3
   gh release view <version> -R elastic/elasticsearch-net-abstractions
   ```

2. Publish it:

   ```
   gh release edit <version> -R elastic/elasticsearch-net-abstractions --draft=false
   ```

That creates the tag on `master` (the bare version, never `v1.2.0`) and starts `release.yml` (`release: published`): it builds
and tests the tag, and pushes the packages to nuget.org (short-lived key from trusted publishing). Watch it with
`gh run list -R elastic/elasticsearch-net-abstractions --workflow release.yml --limit 1`.

## If the draft is wrong

Fix the labels, not the body: `gh pr edit <num> -R elastic/elasticsearch-net-abstractions --add-label <label>`, then
`gh workflow run release-drafter.yml -R elastic/elasticsearch-net-abstractions` to rebuild the draft. The version follows the
highest label since the last release: `breaking` is major, `feature` or `enhancement` minor, anything else patch. To
release another version, ask the user, who changes the tag of the draft in the GitHub UI.
