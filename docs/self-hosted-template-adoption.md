# Self-hosted template adoption

Recorded: 2026-12-05. Review: 2026-12-12. Owner: application maintainer.

This application adopts self-hosted-blazor specification 0.3. The template is copied or forked and its reusable source is vendored into the application; builds require no private runtime library feed. The implementation uses .NET 11 with SDK 11.0.100. The template's configured-listener health fix is revision f89fa1086634071debd7d04a4a6fe6f3a9c58c1e.

The application vendors SelfHosted.AppShell source at revision ca8c540bb77446f7d56d9efba5d4c9b5314cd667. Its vendor-manifest.json records 13 maintained files and their hashes. The Git attributes preserve bytes across checkout. The original product artwork and application authorization remain owned by this repository.

## Compatibility and evidence

The candidate starts from 2a5f95a, with the reconciled application/deployment changes and the template adoption. Existing accounts, application data, encryption identity and enabled remote interfaces remain application-owned. Production replacement uses the existing deployment contract with an immutable image and retained rollback material. The deployment evidence below identifies the tested source inputs; release commits can also contain documentation, version and workflow updates.

583 Windows and 579 Linux streaming checks; full-volume clone/catalog/media/key continuity; TFTP byte comparison, BIOS/UEFI/iPXE DHCP, TCP portmapper, NFS/MOUNT exports, mount and root GETATTR; live NFS checks.

The retained runtime build archive has source-manifest SHA-256 7b0d9dfd23c5337e7b451652e8a7c9d898ab3ef756e0cb53d120b70067a54ae1. Later source-control metadata and this record do not retroactively change that archive identity. The three pending service-adapter replacements will receive separate source and image identities after Linux acceptance.

## Exceptions and remaining work

Host networking, privileged network listeners and root container execution remain compatibility exceptions for the boot-service appliance. Normal self-contained runtime publication is retained for server-side Blazor; no NativeAOT. Invariant globalization remains a documented application constraint. No physical operating-system boot or installed Windows Service/systemd acceptance is claimed.

For browser consumers, Light/Dark/System, local icon/manifest assets and relevant connection states were exercised during adoption. First-paint capture, complete keyboard traversal and real retry/resume acceptance remain open. No macOS or installed native service-manager support is claimed by this record.

Recommended next action: application maintainer to review the source handoff and deployment evidence. Application maintainer owns broader platform/accessibility acceptance and future template merges. Keep rollback backups and images until the deployment review is accepted.

## Appearance correction, 2026-12-05

This amendment supersedes the earlier appearance policy and deployed identities above. Specification 0.4 follows the computer light/dark preference by default and updates live. If no preference can be determined, the fallback is dark. The added appearance controls are removed, and their saved overrides are ignored.

The vendored UI is pinned to a356b8285f6cddd22502f995c8399c743085aa03; the private template is ddce3fc9a34c1aff91020ce8866d8189822e0007. The final deployed image is sha256:fe85b9025f7dec966fa4fe4f0bbdcfeb661823afa31e2e44322e4dc93eb87d57, with source-manifest SHA-256 e94134610b94a5a77a5af0b94f2c18dca9c31daebdfde4607cfe1021a908c8bc across 112 matching Windows/Linux inputs. Exact manifests are retained in the fleet work directory.

The published image passed cloned-state health, cookie/access, exact local appearance asset and restart checks before replacement. Browser checks cover live light/dark preferences, no-preference dark fallback and the retained-control policy. Actual clicks on the two preserved buttons pass. The shared connection dialog passes all six states in both themes at a mobile viewport. Daybreak, Stashographer and Monkeysphere Web suites pass 67, 222 and 264 tests respectively.

No deployment work remains for this correction. Recommended next action: application maintainer to review release results; users should refresh existing tabs to load the updated shell. Previously documented platform limits remain.

## Release packaging, 2026-12-05

The legacy release flags disabled static web assets and extracted assemblies away from the external asset manifest. The resulting executable failed at startup. Release packaging now keeps static web assets enabled and uses the normal single-file layout. A published Windows package passed startup, native health, the rendered page, its fingerprinted framework script and all three shared shell assets. Linux release jobs perform the same startup and asset checks before packaging. The v1.1.0 workflow was cancelled; v1.1.1 carries the packaging correction. Existing deployed images are unchanged.
