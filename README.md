# Hostpanel Razorpay plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Razorpay on the plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/razorpay) |
[Discord](https://discord.gg/NfqTkyTgD)

**Where to get it.** This plugin has its own page on the [plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/razorpay). **Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an invoice on Razorpay's own
hosted page; the plugin reads the payment's state, reports it to the host and refunds it on request. It is an
external plugin: a separate .NET class library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `razorpay`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.5.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Razorpay API | Notes |
|---|---|---|
| Start a payment | `POST /v1/payment_links` | One full-amount link (`accept_partial` false, no reminders) tagged with the order number as `reference_id`, with the host's return address as `callback_url`. The payer is redirected to the link's `short_url`. Only a `razorpay.com` or `rzp.io` address is ever returned to the host. The return address must be an absolute `https` address. Razorpay has no idempotency key for creating a link; the host makes a new order number per attempt. An order number longer than Razorpay's 40 character reference limit is replaced by the start of its SHA-256 digest, never cut. |
| Read the status | `GET /v1/payment_links/{id}` | Pending until the link is paid. A `paid` link with a `captured` payment is `Paid` with the payment id as transaction id and the payment's amount and currency, which the host compares with the invoice. `expired` and `cancelled` links are declined. |
| Refund | `GET` link, `GET /v1/payments/{id}/refunds`, then `POST /v1/payments/{id}/refund` | Full or partial. Razorpay has no idempotency key for refunds, so the host's refund id is stored in the refund's `notes` (`hostpanelRefundId`). A retry first looks that id up among the payment's refunds and answers the first refund instead of making a second one. A `failed` or unknown refund is raised, never reported as done. A `pending` refund is accepted. |
| Receive a webhook | none, checked locally | Delivered by the host to the plugin's callback route; see "Webhooks" below. |

Status mapping: link `paid` with a captured payment is paid; `created`, `partially_paid` and every unknown status are
pending; `expired` and `cancelled` are declined. A paid link whose payment was refunded in full is pending, not declined:
the SDK has no refunded state, and declined would tell the host the session is dead so another payment may open against
money that was taken and returned. An unknown status can never count as paid. A link id Razorpay does not know (a fetch
answered `400` or `404`) is declined; an outage is raised so the host asks again.

Amounts: the currencies offered all have two decimals in ISO 4217 and in Razorpay, so the host's minor units are exactly
the amount Razorpay takes, with no conversion. A currency must be enabled on the Razorpay account before it can be charged.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `key_id` | text | yes | Key id from the Razorpay dashboard. An id starting with `rzp_test_` uses test mode, `rzp_live_` uses live mode: Razorpay has one API host, and the key picks the mode. |
| `key_secret` | secret | yes | Secret of the same key pair. Stored encrypted by the host and never logged. It also signs the payment link return. |
| `webhook_secret` | secret | no | The secret entered when the webhook was added in the Razorpay dashboard; needed only to verify webhook deliveries. |
| `currency` | select (12 currencies) | yes | The one currency the plugin charges in, default `INR`. The host offers Razorpay only for invoices in this currency. |

Use test keys while testing and live keys in production; Razorpay issues separate keys for each.

## Webhooks

The plugin declares one callback route in `plugin.json` (`api.callbacks`, with the `endpoints` capability) and receives it
through `IPluginEndpoints`. In the Razorpay dashboard add a webhook with this URL, replacing the host name with your
panel's, choose a secret and paste it into the `webhook_secret` setting, and subscribe it to `payment.authorized`,
`payment.captured`, `payment.failed`, `payment_link.paid`, `payment_link.expired`, `payment_link.cancelled`,
`refund.processed` and `refund.failed`:

```text
https://<your panel>/api/plugins/razorpay/callback/webhook
```

(`/api/plugins/{id}/callback/<path>`, with the plugin id `razorpay` and the path `/webhook`.)

What the plugin does with a delivery:

- It computes the HMAC SHA-256 of the unmodified body with the webhook secret and compares it, in constant time, with the
  `X-Razorpay-Signature` header. A missing header, a different signature and a body changed after signing are rejections,
  answered `400` as plain text that says nothing about why. With no `webhook_secret` saved every delivery is answered `400`.
  The check is local, so it needs no call to Razorpay.
- A verified event is recorded once in the plugin store under the `X-Razorpay-Event-Id` header, with the event type and the
  payment state it implies. A redelivery of the same event is answered `200` and changes nothing.
- An event type the plugin does not act on, or one without a usable event id, is answered `200`, so Razorpay does not keep
  retrying it.
- The SDK gives a callback no way to settle a payment, so the webhook never decides a payment's state. Payments settle
  through `GetStatusAsync`, which the host's reconciliation polls and which always reads Razorpay's own state.

`RazorpayPaymentGateway.HandleWebhook(RazorpayWebhookDelivery)` is the verification the endpoint uses; it returns the
verification result and the parsed event (type, event id, payment id, payment link id and the payment state the event implies).

## Return signature

When the payer comes back from a payment link, Razorpay appends `razorpay_payment_link_id`,
`razorpay_payment_link_reference_id`, `razorpay_payment_link_status`, `razorpay_payment_id` and `razorpay_signature` to the
return address. `RazorpayPaymentGateway.VerifyReturn(RazorpayReturn)` checks that signature (the HMAC SHA-256 of
`link id|reference|status|payment id` under the key secret) in constant time. A true answer proves Razorpay produced the
parameters. It is still only a hint: the SDK gives a plugin no hook that receives the return address, so the host decides a
payment through `GetStatusAsync`, never through the return parameters.

## Refunds and cancelling

The host calls `RefundAsync(RefundInstruction)`. Its `RefundId` is stored in the refund's notes, so a retried refund returns
the first refund instead of making a second one, including when the first refund already took the whole payment. The
overload without a refund id always makes a new refund.

The plugin does not implement `IPaymentCancelPlugin`. A payment link nobody pays lapses on Razorpay's side without a call,
and a payment that was captured is undone by a refund, so the host never asks this plugin to cancel.

## Install

1. Download the signed ZIP from the plugin page on the [plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/razorpay) and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey` (the key id and public key are published with the download). A package
   signed with an unknown key is refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, the Razorpay card, enter the keys, use test keys first, save and enable.

## Testing against test mode

Needs a Razorpay account with test keys. Set the test key id and secret, create an invoice in the configured currency, pay it
on the hosted page with a test payment method, return to the panel, and check that the invoice is paid and the Gateway
Transaction Log shows the payment id. Then refund from the admin invoice and check the refund in the Razorpay dashboard.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.Razorpay.sln
dotnet build Innovayse.Hostpanel.Plugins.Razorpay.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.Razorpay.sln -c Release
```

The tests run against a fake HTTP handler that answers canned Razorpay JSON, so they need no network and no credentials.
They cover the request bodies and headers, the redirect, the status mapping, refunds and their retry, authentication,
configuration, webhook and return signature verification, the layer rules, and that `plugin.json` reads as the SDK manifest,
names the entry point and declares exactly the settings the code reads.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Razorpay/
  Domain/            currencies, hosts, signatures, references, status words, link, payment and refund value types, webhook types, enums
  Application/       RazorpayPaymentGateway (the entry point), status mapping, Interfaces/IRazorpayApi (the port)
  Infrastructure/    RazorpayApiClient, request bodies, endpoints, Dtos/ (Razorpay JSON), Configuration/, Exceptions/, Webhooks/
  plugin.json        the manifest shipped in the package
  assets/icon.svg    the plugin icon named by "icon" in plugin.json (plain SVG, no script or external reference)
screenshots/         the cover and screenshots the marketplace shows (WebP, at most 2 MiB each), shipped in the package
design/              the editable SVG source of every image (not packaged)
tests/Innovayse.Hostpanel.Plugins.Razorpay.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                              the house rules for this repository (start with rules/README.md)
.github/workflows/                                  ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`. In short: XML documentation on every type and member including private ones and tests,
braces on every block, one type per file, closed value sets are enums, and a secret is never logged or put in an exception
message.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow.

1. Raise `<Version>` in `src/Innovayse.Hostpanel.Plugins.Razorpay/Innovayse.Hostpanel.Plugins.Razorpay.csproj` and `version` in
   `plugin.json` to the same number, and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package, the marketplace shows that section as the release notes, and the release stops without it.
2. Merge to `main` once `ci.yml` (build with warnings as errors, tests, package check) is green.
3. Create the tag `vX.Y.Z` on the merged commit and push the tag. `release.yml` checks that the tag, the project version
   and the manifest version agree, builds and tests, then waits for a reviewer to approve the `release` environment.
4. After approval it stages exactly `Innovayse.Hostpanel.Plugins.Razorpay.dll`, `plugin.json`, `CHANGELOG.md`, `assets/icon.svg` and the `screenshots/` images (no SDK or host assembly), signs the folder with the Hostpanel
   `PluginSigner`, zips it as `hostpanel-razorpay-X.Y.Z.zip` and publishes a GitHub release with the zip and its SHA-256.
5. The `publish` job then uploads that same zip, downloaded from the GitHub release, to the plugin marketplace
   (`POST /v1/plugins/razorpay/versions`).

One-time setup by the repository owner:

1. Generate a key outside any git working tree and keep it offline: in a Hostpanel checkout run
   `dotnet run --project backend/tools/Innovayse.Hostpanel.PluginSigner -- keygen razorpay.key`. Publish the printed public key
   and choose a key id.
2. Create the environment `release` (Settings, Environments) with required reviewers and deployment tags limited to `v*`.
   Add the environment secrets `PLUGIN_SIGNING_KEY` (the content of the key file) and `PLUGIN_SIGNING_KEY_ID`.
3. Add the repository variable `HOSTPANEL_SIGNER_REF`: the full commit SHA of the public Hostpanel repository the signer is
   built from. A commit, never a branch, so the tool that touches the key cannot change under a release.

**Marketplace.** Required configuration, by name only:

| Name | Kind | Where | Meaning |
|---|---|---|---|
| `HOSTPANEL_PLUGINS_API_KEY` | secret | `release` environment | Upload-only organization API key (`hpk_` prefix) of the official publisher. |
| `HOSTPANEL_PLUGINS_API_URL` | variable | organization or repository | The https origin of the marketplace API: an `innovayse.com` subdomain (`https://<name>.innovayse.com`), without a path, port or user info. |

The `release` job refuses to start when either is missing or the URL is not an `innovayse.com` https origin, before
anything is signed or released, so publishing is never skipped silently. A re-run is safe: when the GitHub release for the
tag already exists, the `plan` job makes the build and sign jobs skip, and the `publish` job uploads the signed zip
downloaded from that release, so the marketplace always gets the same bytes. To retry only the upload for an existing
release, run the `Release` workflow by hand (workflow_dispatch) from the tag ref itself and enter the same tag as the `tag`
input. The plugin id `razorpay` must already exist under the official publisher before the first upload.

A signature does not block a downgrade: to revoke a bad release, remove its public key from `PluginSigning:OperatorKeys`.

## Assumptions to verify in test mode

The behaviour below follows Razorpay's published REST documentation and has been tested only against canned answers. Confirm it
with test keys before going live:

- The create answer carries a `short_url` on a `razorpay.com` or `rzp.io` host.
- A fetched payment link lists its payments in `payments`, each with `payment_id`, `status` and `amount`, and a captured
  payment there has the status `captured`.
- Razorpay answers `400` or `404` when a payment link id is not known.
- A payment link with a reference id that was already used is refused; the host's order numbers are unique per attempt.
- The refund list returns the `notes` stored on a refund, as an object, or as an empty array when there are none.
- A `payment_link.paid` event carries the link under `payload.payment_link.entity` and the payment under
  `payload.payment.entity`.

## Security

- The key secret and the webhook secret are `Secret` settings, kept out of logs, exception messages and `ToString`.
- Responses from Razorpay are never copied into errors: a failure carries the operation, the HTTP status, Razorpay's error
  code and its short reason only. Razorpay's free text description is not read.
- Payment link and payment ids are escaped before they are put in a path.
- A webhook or return without a valid signature is refused, and signatures are compared in constant time.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
