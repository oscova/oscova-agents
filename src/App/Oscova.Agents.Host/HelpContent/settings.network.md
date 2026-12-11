# Network

Set listening and public addresses, private fetches and sandbox networking.

## Change network behavior

- Enable **Allow access from other devices** for LAN listening. Set **Port** from 1 to 65535. Both require restart.
- **Allow fetching local and private-network URLs** permits trusted loopback and private pages. Reserved, link-local, multicast and other non-routable targets stay blocked.
- **Allow sandbox network access** covers ordinary online Docker and Microsoft MXC shell runs. This Admin setting defaults off for all users, who cannot override it.
- **Save Network Settings** applies edits. Confirm before interrupting affected work. **Reset** discards unsaved edits. Public URL and private fetch changes apply on save.

> Local-only and air-gapped runs disable sandbox networking. Allowed container traffic stays outside Oscova's egress ledger.

## Choose and share an address

- **Auto-detected network URL** uses an available LAN address and active port with network access enabled. **Custom URL** requires an absolute address.
- For HTTPS, enter the host's Tailscale Serve address. Sign in and unlock normally.
- **Effective Public App URL** supplies absolute links and the scannable, downloadable **QR Code**. **Active Server URLs** lists startup listeners.
- Custom URLs do not configure listeners, proxies or OAuth callbacks. OAuth uses the current browser-facing address.

## Related

- [Privacy](settings.privacy.md) - public agent egress.
- [Connected Accounts](settings.connected-accounts.md) - OAuth connections.
