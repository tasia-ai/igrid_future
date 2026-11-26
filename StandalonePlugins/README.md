# Standalone removable plugins

## Scope

- Restart: existing region restart scheduling, countdowns and viewer dialogs.
- Experience: existing experience capabilities, permissions, storage and scripting where supported by upstream hooks.
- JoinAPI: existing /1-join account registration service, preserving authentication and validation.
- DisplayNames: existing display-name read/update capabilities, viewer notifications, persistence and cross-region consistency; preserve existing names and enforce authorization and rate limits.

## Non-negotiable compatibility contract

Use only existing upstream extension interfaces and supported service loaders. No changes to upstream source, no replacement of upstream binaries, no runtime patching. Each plugin must install and uninstall independently using its own files and optional configuration; if a loader requires explicit configuration, document the exact removal steps. Prefer plugin-owned storage and never destructively migrate upstream tables. Preserve existing records through an explicit, optional migration. Do not override an existing CAPS handler unless the upstream API supports safe replacement. Unsupported capabilities must be documented rather than implemented by patching the host.

## Validation

Build separately against supported clean OpenSimulator and Tranquillity releases. Test install, feature behavior, restart, removal and restart for each plugin independently. Verify original binary SHA-256 hashes remain identical. For DisplayNames, test viewer get/set/reset, persistence, permissions, cache invalidation, cross-region visibility and behavior after removal. For Experience, verify native LSL API availability; report gaps. For JoinAPI, test authorization, validation and duplicate accounts. For Restart, test cancellation and countdown.

Status: extraction requirements only; implementation and runtime validation pending.
