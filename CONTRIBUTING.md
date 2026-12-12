# Contributing to ZedSnap

## Commit messages

Use [Conventional Commits 1.0.0](https://www.conventionalcommits.org/en/v1.0.0/)
for every new commit. Write the subject as `type(scope): summary`. The
scope is optional.

- Use `feat` for a new feature and `fix` for a bug fix. Other common types
  include `docs`, `test`, `refactor`, `perf`, `build`, `ci`, and `chore`.
- Use a short scope such as `macos`, `windows`, or `core` when it helps
  identify the affected component.
- Start the summary with an imperative verb in lowercase. Omit the final
  period. Describe one logical change per commit.
- Keep every line within 72 columns, including the type and scope.
  Separate the subject, optional body, and footers with blank lines.
  Use the body to explain why the change is needed.
- Mark a breaking change with `!` before the colon and explain how to
  migrate in a `BREAKING CHANGE:` footer. This includes incompatible
  changes to command-line flags, exit codes, or clipboard behavior.

### Examples

```text
fix(macos): match toolbar icons and app artwork to Windows
build(macos): reuse the local signing identity across builds
test(core): reject ambiguous scrolling overlaps
docs: document commit message conventions
```

To enable the repository's line-length check for this checkout, run
`git config core.hooksPath .githooks`. The hook checks line length only.
