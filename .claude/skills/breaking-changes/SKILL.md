---
name: breaking-changes
description: Decide whether a change is breaking and label it. Use when labelling a PR, when a change touches public API or observable behaviour, or when the user mentions breaking changes, semver, or a major version.
---

# Breaking changes

Every PR carries a release label (the `pr-labels` check enforces at least one). release-drafter turns the labels into
the next version: `breaking` is a major release, `feature` or `enhancement` a minor one, anything else a patch
(`.github/release-drafter.yml`).

## Is it breaking?

Label it `breaking` when a consumer who upgrades must change something or gets different behaviour:

- a public type, member, parameter or overload is removed, renamed or changes signature;
- a default, an output format, an exit code or a thrown exception changes;
- a target framework is dropped, or a minimum dependency version rises enough to force consumers to upgrade.

These are not breaking: adding API, internal changes, fixing behaviour that contradicted the documentation (label
that `bug` and say so in the PR body).

A maintainer decides what is breaking and sets the label. Do not add `breaking-allowed` without the user's go-ahead. The
`assembly-differ` check compares the pull request with the `api/` files, sets `breaking` or `feature` itself from the public API
and fails a break until `breaking-allowed` is on the pull request. After an intended API change run `mise run api` and commit the
`api/` files.

## In the PR body

A `breaking` PR states what a consumer must change, in a **Breaking** line (see the pr skill).

## Labels

`scripts/sync-labels.sh` makes the repository's labels match `.github/labels.tsv`.
