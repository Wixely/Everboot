<p align="center">
  <img src="docs/assets/everboot-logo-retro.png" width="192" height="192" alt="Everboot logo: a chrome EB monogram on a retro floppy disk">
</p>

# Everboot

> Run a complete PXE boot service, image library, and management workspace from one .NET process or container.

Everboot brings ProxyDHCP, TFTP, HTTP, iSCSI, SMB2, and experimental NFSv3
streaming together behind a server-side Blazor workspace. Drop ISO or IMG files
into the library, supply the iPXE boot loaders, and clients on the same network
receive a generated boot menu. Image overrides and device policies let you tune
the menu without modifying the original media.

## Screenshots

<p align="center">
  <img src="docs/images/everboot_console.png" width="900" alt="Everboot web workspace showing the boot image library">
</p>

<p align="center"><em>Manage boot images, detection results, and downloads from the web workspace.</em></p>

<p align="center">
  <img src="docs/images/everboot_pxe.png" width="900" alt="Everboot iPXE menu showing available boot images and tools">
</p>

<p align="center"><em>Select an image or open recovery tools from the generated iPXE menu.</em></p>

## What it runs

| Service | Purpose |
| --- | --- |
| **DHCP proxy** | ProxyDHCP per RFC 4578: listens for PXE-marked DHCPDISCOVERs, returns an OFFER carrying `siaddr`, `file`, and option 60 = `PXEClient` so the firmware merges it with the IP allocation from your real DHCP server. Detects arch (option 93) and chainloads iPXE clients (user-class `iPXE`) straight to the HTTP menu. Not a full DHCP authority. |
| **TFTP server** | RFC 1350 read-only server with blksize/tsize options. Serves the small bootstrap binaries PXE firmware fetches first (`undionly.kpxe`, `snponly.efi`, `ipxe.efi`) out of `data/tftp/`. |
| **HTTP file server** | Serves `/boot.ipxe` (the dynamic menu) and `/isos/<name>.iso` (the boot payloads) to iPXE. |
| **iSCSI target** | Read-only target on TCP/3260. Exposes each `.iso` as a SCSI CD-ROM and each `.img` as a direct-access disk, with a stable IQN per image (`{IqnBase}:iso-<slug>`). Optional sanboot path — `Iscsi:UseForSanboot=true` switches menu sanboot entries from `http://...iso` to `iscsi:...`, which boots more reliably than HTTP-as-SAN. |
| **SMB2 target** | Read-only SMB 2.0.2 server on TCP/445. Each ISO is exposed as a share named by its slug, backed by DiscUtils streaming the ISO contents on demand — never extracted to disk. WinPE automatically connects and launches Setup from this share. Windows 7 SP1 x64 completed a PXE-started installation to desktop in QEMU with 1 GiB RAM. Public guest-only access with NTLM/SPNEGO wire compatibility (no password verification). |
| **Boot config generator** | Renders the iPXE menu from the contents of `data/isos/` (both `*.iso` and `*.img`). |
| **NFSv3 (experimental)** | Read-only ISO file trees over TCP, with embedded MOUNTv3 and portmapper v2. Compatible Linux live environments mount these trees after kernel handoff instead of downloading the whole payload into RAM. |
| **Management workspace** | A server-side Blazor interface for the image library, detection results, per-image boot settings, device policies, policy previews, and NFS read counters. |

## Image settings and device rules

Open the web library and select **Detection & boot settings** on an image.
The page shows its detected profile, volume label, filesystem, Windows generation,
live filesystem and usable boot recipes alongside the effective settings.
Override the name, profile or preferred method, or supply custom Linux kernel,
initrd and arguments. **Reset to detection** removes the overrides. Original
ISO/image files are never changed by these settings.

**Device rules & preview** lets you match a MAC address, an IP address or a CIDR
subnet. When both MAC and IP are set, both must match. Enabled rules run in
ascending priority order; the first match wins (ties sort by rule ID).
Choose either a menu containing selected images or a single image to boot
directly with no selection screen. An empty selected list shows no images;
“All current and future images” follows the library. Unmatched devices see the
normal library. Use the preview before rebooting a device.

A missing forced image or pre-handoff failure stops the client without offering
another OS. These rules cannot control errors after the OS takes over.
They control boot behaviour, **not authorization**: iPXE reports its MAC/IP,
and direct HTTP, SMB, NFS and iSCSI access remains unchanged.

Settings persist in `<DataDirectory>/boot-policies.json`, outside the `isos`
folder, so the ISO library may remain a read-only NAS mount. Back up this file
with the server configuration. Saves are atomic and stale forms are rejected.
Invalid policy files stop catalog initialization rather than silently ignoring
device restrictions. Restart after manually editing this file.

Editing works locally on the server by default. Remote saves require
`Everboot:Http:ManagementKey` (environment variable
`Everboot__Http__ManagementKey`) and the key entered in the form. Keep the key
out of committed configuration and use a trusted management network or TLS
reverse proxy; the built-in listener is HTTP. Page forms include CSRF protection.
Do not expose the loopback listener through an untrusted proxy: a loopback proxy
connection is treated as local. The UI itself remains readable from the LAN.

The management workspace is implemented with server-side Blazor. Kestrel hosts
it together with the PXE download routes on `Http:Port` (8080 by default), so
Everboot remains a single process with one HTTP port. The same range-serving
implementation is exercised through both Kestrel and the transitional listener
in the transport probe.

An explicitly selected unavailable method fails instead of silently changing
methods. Custom kernel/initrd paths must exist inside the image; network and
filesystem drivers still need to be included by the OS. This feature does not
make every ISO compatible with PXE or guarantee streaming.

## Streaming boot (experimental)

Everboot embeds a read-only **NFSv3 server in the same C# process**. Each
ISO becomes an export at `/<image-slug>`, backed directly by DiscUtils. There is
no ISO extraction, separate NFS daemon, initramfs modification, or new native
dependency. The client loads its kernel and initrd, then mounts the ISO's full
file tree over NFS and reads the live filesystem on demand. This preserves
multiple SquashFS layers and installer files instead of guessing a single
root filesystem to download.

Drop images into `data/isos`, start Everboot, network-boot a client, and select
an image once. Compatible Casper and Debian Live layouts prefer NFS automatically.
**Advanced boot options** retains the download-to-RAM and SAN alternatives.
Failures before kernel handoff return to that menu without an automatic retry
loop; failures after handoff require rebooting the client.

The web library shows streaming candidates, download-to-RAM methods, missing
wimboot, NFS listener state, and NFS read counters. Counters are since startup,
exclude HTTP kernel/initrd transfers, and update when the page is reloaded.

Verified in an isolated BIOS PXE test: Debian Live 13.7.0 standard reached its
login shell with 1,024 MiB RAM, a 2.02 GB ISO, and no attached disk/CD. The guest
mounted the ISO-backed NFS export; the image was not modified or extracted.
See [test evidence and remaining coverage](docs/pxe-streaming-investigation.md).

### Compatibility and limits

- Windows 98 SE now has an opt-in DOS PXE prototype: a small generated startup
  image plus a read-only FAT16 view streamed directly from the original ISO.
  It reached graphical Setup and the product-key screen with 128 MiB RAM and
  no attached CD. Full installation and first reboot remain unverified; the
  diagnostic workflow still requires manually starting Setup. See
  [Windows 98 PXE evidence and preparation](docs/windows98-pxe.md).

- Ubuntu/Mint/Pop Casper layouts (`casper/vmlinuz` and `casper/initrd` or
  `initrd.lz`) and Debian Live-family layouts (`live/vmlinuz`, `live/initrd.img`)
  receive experimental NFS recipes when their live filesystem is present.
  Detection checks file layout, **not initramfs driver contents or successful
  boot**. Renamed kernel paths, customized network initialization, distro-specific
  boot arguments, and multi-layer `layerfs-path` selection may need new profiles.
- The OS needs working NIC and NFS client support in its initramfs. The recipes
  use IPv4, NFSv3 over TCP, an explicit NFS port, MOUNT discovery through
  portmapper on TCP 111, read-only mounts, and no lock daemon. They do not use
  `fetch=`, `url=`, or `toram` on the streaming path.
- Kernel, initrd, application working memory, reclaimable page cache, and the
  writable live-session overlay still consume RAM. The ISO itself does not need
  a reserved client RAM region. The server and network must remain available.
- Windows uses wimboot plus generated startup files to initialize WinPE networking
  and launch Setup from the ISO-backed SMB share when SMB is enabled on TCP 445.
  Windows 7 SP1 x64 completed installation to desktop in a BIOS QEMU PXE test
  with 1 GiB RAM and a blank 32 GiB target disk. The unchanged 3.32 GB ISO stayed
  on the server. Newer Windows and UEFI remain unverified; a diskless Windows
  driver is not implemented.
  Unknown/raw images retain compatibility paths; SAN boot alone does not prove
  that the OS can keep using the network disk after firmware handoff.
- This server exposes a read-only ISO9660/Joliet or UDF view. It does not preserve
  Rock Ridge POSIX symlinks/permissions or provide a general-purpose writable NFS
  filesystem. Handles expire when the server restarts or the image changes.
- Use a trusted boot network: exports are readable without authentication or
  encryption, like the existing HTTP image catalog. Do not replace an ISO during
  an active boot. No local target disk is written by the streaming service.

### Legacy operating systems

Bare-metal legacy support is experimental; **Windows 9x and XP boots have not
been verified**. Selecting an image still chooses a method automatically. Windows 9x
is no longer blocked from attempting boot, and NT/2000/XP media retains the SAN
path. These Windows paths require BIOS/CSM; UEFI clients receive an explanation
before downloading the image. Nonbootable installation CDs still need separate
boot media; detecting setup files does not make a CD bootable.

HTTP and iSCSI ISO boot uses CD drive `0xe0`, keeping the local hard-disk number
available. Raw disk images use `0x80`. The RAM fallback now distinguishes ISO,
floppy, and hard-disk images and rejects UEFI before downloading. Small DOS
floppies can use this fallback without reserving RAM for a full installation CD.
It still loads the entire selected floppy into RAM.

| OS/media | Current path | What remains |
| --- | --- | --- |
| DOS boot floppy | BIOS MEMDISK floppy | Real boot and conventional-memory checks |
| Bootable DOS/9x CD | BIOS HTTP/iSCSI SAN attempt | Compatible BIOS/El Torito DOS CD driver and access after boot |
| NT/2000/XP/2003 | BIOS SAN attempt | OS-specific NIC/storage integration; unmodified setup can lose the source after handoff |
| Older Linux | Detected kernel/initrd recipe or SAN attempt | Distribution-specific initramfs network/NFS support; NFSv2-only clients are unsupported |

Firmware disk hooks are not a universal OS storage driver. DOS/9x can use BIOS
disk access, while protected-mode native drivers may bypass it. Everboot's SMB2
server is not a source for stock SMB1-only DOS/9x/XP clients. See the primary
[MEMDISK compatibility notes](https://wiki.syslinux.org/wiki/index.php?title=MEMDISK)
and [iPXE SAN boot documentation](https://ipxe.org/cmd/sanboot).

**QEMU is the PXE test client.** The current investigation boots its NIC into
Everboot with no ISO attached, then tests continued OS-native network reads.
Linux live tests are diskless; Windows installation tests use a fresh blank
target disk. See [PXE streaming investigation](docs/pxe-streaming-investigation.md).
Earlier virtual-CD tests below are a separate experiment and do not establish
PXE compatibility.

### Earlier virtual-CD client experiment (not PXE validation)

Run the **same executable on the computer that will display the VM**:

```powershell
.\Everboot.exe --client http://boot-server:8080
```

The local Blazor library opens automatically on a loopback-only Kestrel port.
Click **Start virtual machine**
beside an image. The launcher detects QEMU beside Everboot in `qemu/`, in its
usual Windows installation directory, or on PATH. A shortcut containing the
command above gives repeatable one-click entry to the library. The server address
is a one-time shortcut setup; no protocol selection is required for each boot.

Install a complete QEMU distribution first; the executable alone is insufficient
because firmware and supporting libraries are also needed. Windows builds
are linked from [QEMU's download page](https://www.qemu.org/download/). On Ubuntu,
install `qemu-system-x86`, `qemu-utils`, and `qemu-system-gui`
for the desktop window. The latter is unnecessary for the headless probe.
QEMU is an external process and is not bundled in the release. No runtime download
or system integration is performed by the launcher.

Optional arguments: `--qemu-dir <folder>`, `--vm-data <folder>`, `--no-browser`.
The launcher prints its local URL when automatic browser opening is unavailable.
Keep the launcher console open; close the guest normally before exiting it.
Ctrl+C stops the library and waits for the guest to close, preserving its stream.

- Everboot reads HTTP ranges into a 64 KiB transfer buffer and supplies a local
  read-only NBD endpoint to QEMU. This avoids the curl/AIO failure reproduced
  with Windows QEMU 11.1.0. ISO bytes are presented to the guest as an IDE CD.
  A range request verifies streaming before launch. The bridge permits eight
  connections and requests up to 32 MiB, streamed without buffering the request
  in full. There is no full-image download or persistent read cache.
- Raw `.img` media use a local QCOW2 overlay over the remote read-only image.
  Small images use a floppy controller; larger ones use IDE. Source images stay
  unchanged. ISO boots receive a separate blank, grow-on-write install disk.
- Presets are DOS/9x (128 MiB RAM, Pentium II, 2 GiB install disk), NT/XP
  (512 MiB, Pentium III, 8 GiB), and newer systems (2 GiB, qemu64, 32 GiB).
  All use BIOS, a single emulated CPU, standard VGA and software emulation (TCG).
  These are compatibility starting points, not verified support for every OS.
- Virtual disks persist under the current user's local application-data folder,
  `Everboot/machines`. Server URL, image size and preset select the saved machine.
  Optional boot profiles and their asset hashes also select the saved machine.
  Changing those selects a different disk. New CD machines boot installation
  media first; later launches prefer their saved hard disk. Raw overlays have a placeholder
  backing filename; the launcher reconnects the current stream when opening
  them. Open them through Everboot, not as standalone QCOW2 files.
  Back up this directory with guests
  stopped. Do not replace source media in place, even with same-size images;
  there is no content hash/version pinning yet.
- Guest networking is disabled. No physical disks, host shares, clipboard,
  guest management port or USB devices are passed through in normal client mode.
  Streaming uses the host's connection and does not depend on guest NIC drivers.
- The loopback-only launcher uses an unguessable session URL and same-origin POST
  checks. The server exposes metadata at `/catalog.json`; it cannot issue QEMU
  commands or choose client filesystem paths. Launches are limited to one guest
  per launcher instance. Close a VM before launching another.
- NBD listens only on a randomly selected IPv4 loopback port and exports only
  the selected image, without writes. It uses the oldstyle NBD handshake supported
  by the tested QEMU versions, not a general-purpose named-export NBD service.

**Verified 2026-10-22:** FreeDOS 1.4 LiveCD (316,557,312 bytes) reached its DOS
prompt in QEMU 8.2.2 on Linux (direct HTTP prototype) and QEMU 11.1.0 on Windows
(the final NBD bridge) with 128 MiB guest RAM and successfully listed the
streamed CD after OS startup. FreeDOS reported insufficient RAM to preload all
packages and used the CD filesystem instead. This establishes boot and continued
media access, not an exhaustive package test or Windows compatibility result.
The host also needs RAM for QEMU; 128 MiB is the guest allocation, not total host
memory. The original ISO remains on the server.

**Additional tests, 2026-10-23:** six of nine supplied images reached a desktop,
installer, or recovery menu. Windows 7 and XP reached Setup, Ubuntu 10.10 Server
reached its installer, SliTaz reached its desktop, and Super Grub2 reached its
recovery menu. Serenity reached its desktop with a diagnostic direct-kernel
configuration. See the
[image-by-image test report](docs/iso-test-matrix.md) for failures, workarounds,
streaming counters, and reproduction details. UDF bridge DVDs now use their UDF
file tree consistently; classic Ubuntu Server and SliTaz receive suitable VM
presets automatically.

**Boot profiles, 2026-10-24:** a server-side `<image>.vm.json` can pair a CD with a
startup floppy or boot a streamed disk with a separate kernel/initrd. Clients
still click Start. Small startup assets are cached on disk and verified by
SHA-256; the main image remains streamed. The supplied Serenity image reached
its desktop through this normal launch path, and CD/floppy pairing reached the
FreeDOS startup UI. See [configuration and examples](docs/vm-boot-profiles.md).
Missing or invalid profiles block only the affected image with a repair message.

**Nonbootable Windows 98 CDs:** `Everboot --prepare-win98 <image.iso> <data/tftp>`
now creates startup support from the user's CD using our own bootstrap and the
Windows cabinet API. The supplied retail CD reached graphical Setup, with a
streamed CD and a newly initialized virtual FAT16 disk. No external startup
floppy or third-party bootloader is bundled. Preparation currently requires
Windows; full installation remains unverified. See [instructions and limits](docs/own-bootstrap.md).

**Installation tests, 2026-10-24:** Windows 7 SP1 and the supplied modified XP
image completed installation to their local virtual disks using streamed ISOs.
Both also passed a cold relaunch to their desktops. See the
[installation report](docs/installation-validation.md) for evidence and limitations,
including XP's optional Firefox installer requiring a newer CPU instruction set.

The integration suite covers catalog metadata, range preflight, launch arguments
and HTML escaping. Chromium verified the Start action, running/closed status,
duplicate-launch disabling, mobile layout, and rejection of cross-origin POSTs.
Real QEMU NBD reads and overlay persistence passed on Windows
(QEMU 11.1.0) and Linux (QEMU 8.2.2). `tools/VmProbe` exercises this path:

```powershell
dotnet run --project tools/VmProbe -c Release
dotnet run --project tools/VmProbe -c Release -- path/to/freedos.iso
```

The second command is interactive: `key ret`, `shot /absolute/screen.png`,
`wait 30`, `stats`, and `quit`. It uses a temporary local server, a temporary VM disk, and
a loopback QMP port; it deletes its test tree on exit. Supply your own licensed
media; no OS images are distributed with Everboot.

For repeatable investigations:

```powershell
dotnet run --project tools/VmProbe -c Release -- --inspect testisos
dotnet run --project tools/VmProbe -c Release -- path/to/image.iso --profile classic --script commands.txt
dotnet run --project tools/VmProbe -c Release -- path/to/windows7.iso --verify-wim
```

Script files contain the same commands, one per line; `wait` accepts 0-300
seconds. `--verify-wim` checks Windows detection and matching WIM headers through
HTTP, the NFS export backend, and the SMB share backend without starting QEMU.
`--raw` treats a misleadingly named file as a disk image; `--qemu-args file.json`
adds an explicit JSON string array of local diagnostic arguments. These switches
belong to the test harness and are never accepted from the server catalog or
client web UI. By default, scripts use disposable disks deleted when the probe
exits. `--machine-data`, a fixed `--port`, and a new `--server-data` folder allow
installation and cold-relaunch tests with saved disks; see the
[probe instructions](docs/vm-boot-profiles.md#repeatable-installation-tests).

Remaining work (owner: maintainer): validate Windows 95/98/ME, NT/2000 and stock XP
setup through reboot and installation, validate matching DOS startup media,
test network interruption/recovery, and build a small PXE client
appliance if booting without an existing host OS is required. Recommended next
step: use the generated Windows 98 startup support and verify
installation to the virtual disk. Secure Boot, UEFI guests, sound,
acceleration and unattended installation are not implemented by this client.

### Configuration and deployment

NFS defaults to TCP **111** (portmapper v2), **2049** (NFSv3), and **20048**
(MOUNTv3). Allow these on the boot network alongside the existing PXE/HTTP ports.
No NFS UDP ports or host OS NFS service are required. If a host NFS/rpcbind service
already occupies a port, choose different ports; generated recipes include them.
`Development` binds NFS to loopback on 32111/32049/32048, so it is not a LAN boot
configuration. Use Production for real clients and set `Everboot:Dhcp:ServerAddress`
to a reachable IPv4 address when HTTP uses a hostname or reverse proxy.

```json
"Nfs": {
  "Enabled": true,
  "BindAddress": "0.0.0.0",
  "Port": 2049,
  "MountPort": 20048,
  "PortmapperPort": 111,
  "MaxConnections": 32
},
"Menu": { "OneClickBoot": true }
```

These sections belong inside `Everboot`. Environment equivalents include
`Everboot__Nfs__Enabled=false` to restore download/SAN defaults and
`Everboot__Menu__OneClickBoot=false` to restore the per-image method submenu.
Build the current source locally for Docker (`docker build -t everboot:dev .`).
Host networking remains the supported deployment model. Normal .NET single-file
publishing is retained for server-side Blazor; NativeAOT is not used.

### Verification and next acceptance test

Run the dependency-free integration probe:

```powershell
dotnet build Everboot.sln -c Release
dotnet run --project tools/StreamingProbe -c Release
```

The probe creates temporary **synthetic, non-bootable** ISOs and checks generated
recipes, one-selection routing, missing-file handling, NFS reads/EOF, read-only
errors, directory pagination, stale handles, malformed requests, and fragmented
TCP RPC. VS Code includes a `Streaming integration checks` debug configuration.
Run with `-- --serve` to keep its fixture available for ten minutes. On a Linux
host with NFS client support, an independent kernel mount can be checked with:

```sh
mkdir -p /tmp/everboot-nfs-check
sudo mount -t nfs -o ro,nolock,vers=3,proto=tcp,mountproto=tcp,port=32049,mountport=32048 127.0.0.1:/ubuntu /tmp/everboot-nfs-check
sha256sum /tmp/everboot-nfs-check/casper/filesystem.squashfs
ls /tmp/everboot-nfs-check/casper
sudo umount /tmp/everboot-nfs-check
rmdir /tmp/everboot-nfs-check
```

Compare the hash with the probe's printed expected hash. A Linux system without
`mount.nfs` can use `mount -i` with the additional option `addr=127.0.0.1` if its
kernel supports NFS's text mount interface. The `--serve` probe listens on loopback.

Verified on 2026-10-22: Release build; self-contained Windows executable startup;
470 protocol/integration checks on Windows and
Linux under WSL; an independent Linux-kernel NFSv3 mount reading the complete
12 MiB fixture with an exact SHA-256 match, listing 203 entries, and rejecting a
write; Chromium desktop/mobile library layout. These NFS checks are **not** a
completed Linux OS boot or a measured low-RAM acceptance result. The separate
QEMU/FreeDOS boot validation is documented above.

**Next action (owner: maintainer):** boot a real Debian Live ISO, then an Ubuntu
ISO, in a disposable VM with less RAM than the ISO size but enough for the distro's
working set. Record ISO checksum, architecture, BIOS/UEFI mode, RAM, time to desktop,
NFS bytes read, and continued reads after login. Test network reconnection, concurrent
clients, and Secure Boot separately. Complete those checks before promoting the
streaming path from experimental status; no universal ISO compatibility is claimed.
Protocol basis: [NFSv3](https://www.rfc-editor.org/rfc/rfc1813),
[Casper](https://manpages.ubuntu.com/manpages/jammy/man7/casper.7.html), and
[Debian live-boot](https://manpages.debian.org/trixie/live-boot-doc/live-boot.7.en.html).

## The data folder

Everboot serves everything out of a single data directory (default `./data` next to the binary, `/data` in Docker, `Everboot:DataDirectory` to override):

```
data/
|-- isos/    drop *.iso and *.img files here
`-- tftp/    iPXE and optional helper binaries
```

Add or remove an ISO and the menu updates within ~500 ms - no restart needed. The file name (minus `.iso`) becomes the menu label; rename it to whatever you want users to see.

## How a client boots

1. Client firmware PXE-boots and broadcasts DHCPDISCOVER (vendor class `PXEClient`, arch in option 93).
2. Your network DHCP allocates an IP as normal. Everboot's proxy sees the same DISCOVER, recognises the PXE marker, and answers with `siaddr` = Everboot and `file` = the iPXE loader matching the client's arch (`undionly.kpxe` for BIOS, `snponly.efi` for UEFI x64, `snponly-arm64.efi` for ARM64, etc.). The client merges both replies.
3. Client TFTPs the iPXE binary from Everboot and runs it.
4. iPXE does its own DHCPDISCOVER, this time with user-class `iPXE`. Everboot recognises that and answers with `file` = `http://<everboot>:8080/boot.ipxe`, so iPXE chainloads the menu directly over HTTP.
5. The menu is rendered. Compatible Linux live layouts prefer direct kernel/initrd boot with NFS. Unknown images use `sanboot http://<everboot>/isos/<name>.iso` as a compatibility attempt. For Windows ISOs the entry runs the `wimboot` chain, with `iseq ${platform} efi` branching when the ISO contains both BIOS and UEFI boot files.
6. User picks an entry and boots.

`sanboot` supplies a firmware-visible disk; continued access after OS handoff depends on the image. The experimental NFS recipes above provide OS-native network access for compatible Linux layouts. For **Windows install ISOs** Everboot detects them automatically (looks for `sources/boot.wim` inside the image) and serves the menu entry as a `wimboot` chain. The required files (`bootmgr`, `boot/bcd`, `boot/boot.sdi`, `sources/boot.wim`) are streamed straight out of the original `.iso` on demand via `/iso/<slug>/<path>` - no extraction to disk, no temporary copies. You only need to drop the `wimboot` loader binary into `data/tftp/wimboot` once; Everboot warns at startup if it is missing while Windows ISOs are present.

## Quick start

```powershell
dotnet run --project src/Everboot
```

Then drop an ISO into `data/isos/` and visit `http://localhost:8080/` for the
management workspace. Use **Boot library** to inspect and configure images,
**Device policies** to filter or force a boot choice by MAC/IP, and
**Diagnostics** to review detection results. The generated PXE menu is available at
`http://localhost:8080/boot.ipxe`; files inside an ISO are reachable at
`http://localhost:8080/iso/<slug>/<path-inside-iso>` (used for the Windows boot
chain).

Logs land in the terminal and on disk (`./logs/everboot-YYYY-MM-DD.NNN.log`, daily roll + 10 MB cap). Override the log directory with `EVERBOOT_LOG_DIR`.

> **Privileged ports.** TFTP (`69/udp`) and the DHCP proxy (`67/udp`) need
> admin/root to bind. In Docker that means running with `--cap-add NET_BIND_SERVICE`
> (or just as root, which the bundled image does). The Development profile
> moves TFTP to `6969` and HTTP to `localhost:8080` so `dotnet run` works
> without elevation.
>
## Build a standalone binary

```bash
dotnet publish src/Everboot -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Replace `linux-x64` with `win-x64` for a Windows binary.

## Run in Docker

For a one-off `docker run`:

```bash
docker build -t everboot:dev .
docker run --rm --network host \
  -v /srv/everboot/data:/data \
  -v /var/log/everboot:/var/log/everboot \
  everboot:dev
```

For a real deployment (Portainer, Compose, etc.) use the sample stack at [examples/docker-compose.yml](examples/docker-compose.yml) — it pulls `ghcr.io/wixely/everboot:latest`, uses host networking, bind-mounts `data/` + `logs/`, and has every env-var override pre-documented inline.

`--network host` is the simplest option — PXE/DHCP need raw access to the broadcast domain. Mount your ISO library at `/data/isos/`.

## Configuration

Address detection runs once at startup. Leave `Everboot:Dhcp:ServerAddress` unset,
empty, or `auto` to advertise the selected local IPv4 address. Set
`Everboot:Tftp:BindAddress=auto` and `Everboot:Nfs:BindAddress=auto` to bind those
services to that same address. Existing numeric IP overrides and wildcard
bindings retain their behavior. A manual DHCP advertisement can differ from the
local listener addresses.

Detection uses the OS-selected IPv4 route, then a single gateway-bearing address
or a single usable address. It excludes loopback and link-local addresses. If
the choice is ambiguous or unavailable, startup fails with a configuration error.
For a PXE LAN that differs from the default route, set
`Everboot:Network:InterfaceName` to the interface name or ID. An unknown interface
fails instead of falling back to another network. Numeric address overrides take
precedence over automatic selection.

NFS boot arguments use the resolved advertised address even when the HTTP menu
is accessed through a hostname. Restart Everboot after an address change; it does
not rebind listeners during active transfers.

`appsettings.json` (or `Everboot__*` env vars):

```json
{
  "Everboot": {
    "DataDirectory": "./data",
    "Http": { "Port": 8080, "BindAddress": "+" },
    "Tftp": { "Port": 69, "BindAddress": "0.0.0.0", "MaxBlockSize": 1468 },
    "Smb": { "Enabled": true, "Port": 445, "BindAddress": "0.0.0.0" },
    "Nfs": {
      "Enabled": true,
      "BindAddress": "0.0.0.0",
      "Port": 2049,
      "MountPort": 20048,
      "PortmapperPort": 111
    },
    "Iscsi": {
      "Enabled": true,
      "Port": 3260,
      "IqnBase": "iqn.2026-05.local.everboot",
      "UseForSanboot": false
    },
    "Dhcp": {
      "Enabled": true,
      "Port": 67,
      "ServerAddress": null,
      "BootFiles": {
        "Bios": "undionly.kpxe",
        "Uefi32": "snponly-i386.efi",
        "Uefi64": "snponly.efi",
        "UefiArm64": "snponly-arm64.efi"
      }
    },
    "Menu": {
      "OneClickBoot": true,
      "Title": "Everboot - select an image",
      "TimeoutSeconds": 60
    }
  }
}
```

## License

MIT. See [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Appearance, reconnect states, health and runtime choices are documented in
[Vendored application shell](docs/vendored-shell.md).
