# Contributing

## Git Flow

- `main` contains release-ready commits.
- `develop` is the integration branch.
- Create `feature/<name>` and `bugfix/<name>` branches from `develop`.
- Merge completed work back into `develop`; release branches use `release/<version>`.
- Use `hotfix/<name>` from `main` for urgent production fixes.

## Commit messages

Use Conventional Commits:

```text
<type>[optional scope][!]: <description>
```

Accepted types include `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`,
`build`, `ci`, `chore`, and `revert`. A local commit-msg hook enforces the format.
After cloning, enable the repository hook with:

```sh
git config core.hooksPath .githooks
```

## Changelog

Generate `CHANGELOG.md` from conventional commits with:

```sh
git-cliff -o CHANGELOG.md
```
