# Vendored application shell

Recorded: 2026-12-04. Owner: maintainer. Review before changing runtime or shell versions.

Everboot targets .NET 11 and vendors the MIT-licensed `SelfHosted.AppShell` source.
Its manifest records file hashes; deployment requires no private package feed. Both
the server workspace and local VM launcher use its appearance, icons and reconnect UI.
Icons derive from the existing `app-icon.png`; original artwork remains in place.

The existing management-key contract remains in place. Build diagnostics are visible
to local callers or after the configured management key is accepted. They use the shared
build-identity reader without adding a separate account or changing boot-client access.
The boot policy file remains a versioned JSON document; this application has no database.

`/health/live` reports process availability. `/health/ready` checks access to the ISO
and TFTP libraries. Protocol probes separately verify network services; readiness does
not establish that a client can boot an operating system. `--healthcheck` reads the
configured HTTP address and port before starting any service.

The normal .NET runtime is required for server-side Blazor. Self-contained single-file
publishing remains enabled, with native library extraction. NativeAOT is not used.
Invariant globalization remains enabled; localized UI formatting is not claimed.
Windows Service and systemd lifetime hooks are wired, with installation acceptance
tracked separately. Docker retains the existing host-network and privileged-port model.

Container acceptance must include the fingerprinted framework script, vendored shell
assets, configured listeners, policies, media hashes, restart and protocol probes.
Preserve the deployed data-protection directory and existing deployment configuration.
