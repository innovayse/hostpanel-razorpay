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
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Razorpay API | Notes |
|---|---|---|
| Start a payment | `POST /v1/payment_links` | One full-amount link (`accept_partial` false, no reminders) tagged with the order number as `reference_id`, with the host's return address as `callback_url`. The link stops being payable seven days after it is created (`expire_by`); the host opens a new link per attempt. When the host knows the payer's name, e-mail address or phone number they prefill `customer.name`, `customer.email` and `customer.contact`, and nothing is sent to the customer by Razorpay. A phone number is sent only as `+` and digits (spaces, dashes and brackets are removed, 8 to 14 characters in all, which is Razorpay's documented length for `contact`); a number without a leading plus, or one of another shape, is left out rather than guessed or risked as a refused link. Razorpay's documentation says a customer needs a name; if your account enforces that, a payer the host knows no name for may be refused. The instruction fields a payment link has no place for are not used: the payment language (the hosted page has no language parameter), the saved customer reference (the plugin saves no payment method), the billing country, the client tax id and the invoice lines (a payment link takes no billing country, tax id or line items, and a tax id in `notes` would not give a tax invoice), the due date (an overdue invoice can still be paid, and the link already lapses seven days after it is created) and the callback base address (a payment link has no notification address of its own). The payer is redirected to the link's `short_url`. Only a `razorpay.com` or `rzp.io` address is ever returned to the host. The return address must be an absolute `https` address. Razorpay has no idempotency key for creating a link; the host makes a new order number per attempt. An order number longer than Razorpay's 40 character reference limit is replaced by the start of its SHA-256 digest, never cut. |
| Read the status | `GET /v1/payment_links/{id}` | Pending until the link is paid. A `paid` link with a `captured` payment is `Paid` with the payment id as transaction id and the payment's amount and currency, which the host compares with the invoice. `expired` and `cancelled` links are declined. |
| Cancel | `GET /v1/payment_links/{id}`, then `POST /v1/payment_links/{id}/cancel` | `IPaymentCancelPlugin`. The link is read first: a `created` link is cancelled, a `cancelled` or `expired` one answers already cancelled, and a link that holds a payment (`paid`, `partially_paid`) or has an unknown status answers not cancellable, with nothing sent. A cancel that Razorpay refuses (for example a link paid in between) is raised so the host asks again. |
| Refund | `GET` link, `GET /v1/payments/{id}/refunds`, then `POST /v1/payments/{id}/refund` | `IPaymentRefundStatePlugin`: the start answers completed for a `processed` refund and pending for a `pending` one, and the host reads `GET /v1/refunds/{id}` until it is processed or failed. Full or partial. Razorpay has no idempotency key for refunds, so the host's refund id is stored in the refund's `notes` (`hostpanelRefundId`). A retry first looks that id up among the payment's refunds and answers the first refund instead of making a second one. When the host hands back the transaction id the plugin reported (the Razorpay payment id), the refund goes straight to that payment and the link is not read; an older record with no transaction id reads the link as before. A `failed` or unknown refund is raised, never reported as done. A `pending` refund is accepted. |

Status mapping: link `paid` with a captured payment is paid; `created`, `partially_paid` and every unknown status are
pending; `expired` and `cancelled` are declined. A paid link whose payment was refunded in full is pending, not declined:
the SDK has no refunded state, and declined would tell the host the session is dead so another payment may open against
money that was taken and returned. An unknown status can never count as paid. A link id Razorpay says it does not know (a `404`, or a `400` whose error code is `BAD_REQUEST_ERROR` and whose field is `id`; the free text of the error is never read) is declined; every
other failure, including any other `400`, is raised so the host asks again. A paid link whose payment reports no amount, a zero
amount or an unknown currency stays pending, because the host skips its amount and currency check when they are missing.

Amounts: the currencies offered all have two decimals in ISO 4217 and in Razorpay, so the host's minor units are exactly
the amount Razorpay takes, with no conversion. A currency must be enabled on the Razorpay account before it can be charged.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `key_id` | text | yes | Key id from the Razorpay dashboard. An id starting with `rzp_test_` uses test mode, `rzp_live_` uses live mode: Razorpay has one API host, and the key picks the mode. |
| `key_secret` | secret | yes | Secret of the same key pair. Stored encrypted by the host and never logged. |
| `currency` | select (12 currencies) | yes | The default currency the plugin charges in, default `INR`. |
| `extra_currencies` | text | no | Further currencies, three letter codes separated by commas, for example `USD,EUR`. The host offers Razorpay for an invoice in the default or in any listed currency, and each link is created in the invoice's own currency. A code the plugin does not charge in is refused. Every currency used must be enabled on the Razorpay account. |

Use test keys while testing and live keys in production; Razorpay issues separate keys for each.

## Settlement

Payments settle through `GetStatusAsync`, which the host polls and which always reads Razorpay's own state, so the plugin works with nothing added in the Razorpay dashboard.

A webhook makes settlement faster and is optional. In the Razorpay dashboard add a webhook that posts to the plugin's callback address, which is the host's plugin callback route for `razorpay` ending in `/webhook`. Choose a webhook secret there, enter the same value in the plugin's `Webhook secret` setting, and activate the events `payment_link.paid`, `payment_link.expired` and `payment_link.cancelled`. The secret is the webhook secret, not the API key secret. The plugin checks the `X-Razorpay-Signature` header (HMAC-SHA256 of the raw body, hex) before it reads anything, and refuses every call while the setting is empty. A webhook never marks anything paid: a verified event only asks the host to read that payment link now, and the host then reads Razorpay's status through `GetStatusAsync`. Every verified event is answered with 200, so Razorpay does not retry it. A host that does not support the request, or ignores it, still settles the payment by its own polling. The plugin needs host 0.12.0 or later.

## What the plugin does not do, and why

- **Capture of `authorized` payments.** Razorpay documents that the `payments` array of a payment link lists captured payments only, so a payment that is merely authorized cannot be seen on the link and the plugin cannot know which payment to capture. Keep automatic capture on, as described below.
- **Saved cards and UPI Autopay.** Razorpay needs the payer's e-mail address and phone number on the registration link and on every recurring debit, with a maximum amount, a frequency and an expiry, and a debit follows a pre-debit notification. The stored credential contract of `Hostpanel.Sdk` 3.19.0 gives the plugin neither a phone number nor those mandate terms, so the plugin does not implement it.
- **GST invoice data.** The host owns the invoice and its tax data; a payment link has no tax or line item fields, and a second invoice on Razorpay would duplicate it.
- **Return-address signature.** The payer's return is only a hint and the status is read from Razorpay, so verifying the signed return parameters would save no call and adds no safety.
- **UPI-only links (`upi_link`).** That flag makes a link payable by UPI alone, which would take card, netbanking and wallet away from the payer.
- **Webhook events `payment.captured` and `refund.processed`.** `payment_link.paid` already asks the host to read the link, and a refund is followed through `GetRefundStateAsync`.

## Why Payment Links and not the Orders API

The plugin uses Razorpay's [Payment Links API](https://razorpay.com/docs/api/payments/payment-links/) and not the [Orders API](https://razorpay.com/docs/api/orders/). Hostpanel's payment contract is a redirect: the plugin returns an address and the payer pays on a page the vendor hosts. An order from the Orders API is only an amount record; it is paid through Razorpay Checkout, a JavaScript widget that has to run in the merchant's own page and then posts a signature back. A payment link is the hosted page itself, so it fits the redirect without any script in the panel, and the plugin never handles card data. The link also carries `reference_id`, `expire_by` and `callback_url`, and it can be cancelled, which the plugin's cancel and status calls use. Refunds are the same for both: they go to the captured payment id.

## Refunds and cancelling

The host calls `RefundAsync(RefundInstruction)`. Its `RefundId` is stored in the refund's notes, so a retried refund returns
the first refund instead of making a second one, including when the first refund already took the whole payment. The
overload without a refund id always makes a new refund.

The plugin implements `IPaymentCancelPlugin` for a link nobody has paid (see the table above). A link nobody pays also lapses on Razorpay's side seven days after it is created, because the plugin sends `expire_by`. A payment that was captured is undone by a refund, so a cancel of a paid link answers not cancellable.

**Capture.** The plugin only counts a `captured` payment as paid. Keep automatic capture switched on for the account (Razorpay dashboard, payment capture settings): a payment that stays `authorized` keeps the link pending, because the plugin does not capture payments itself.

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
configuration, the layer rules, and that `plugin.json` reads as the SDK manifest,
names the entry point and declares exactly the settings the code reads.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Razorpay/
  Domain/            currencies, hosts, references, status words, link, payment and refund value types, enums
  Application/       RazorpayPaymentGateway (the entry point), status mapping, Interfaces/IRazorpayApi (the port)
  Infrastructure/    RazorpayApiClient, request bodies, endpoints, Dtos/ (Razorpay JSON), Configuration/, Exceptions/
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

- The create answer carries a `short_url` on a `razorpay.com` or `rzp.io` host. (Razorpay's documentation lists `short_url` but not its host.)
- A fetched payment link lists its payments in `payments`, each with `payment_id`, `status` and `amount`, and a captured
  payment there has the status `captured`. (Razorpay's documentation lists `payment_id`, `plink_id`, `status`, `amount`, `method` and says the array holds captured payments only; the sample answers in the tests have that shape.)
- A refund read by `GET /v1/refunds/{id}` reports `pending`, `processed` or `failed`.
- Razorpay answers `404`, or `400` with the error code `BAD_REQUEST_ERROR` and the field `id`, when a payment link id is not known.
- A link created with `expire_by` seven days ahead is accepted, lapses at that time and is then reported as `expired`.
- `POST /v1/payment_links/{id}/cancel` on an unpaid link answers the link with the status `cancelled`, and refuses a link that was paid in between.
- A payment link with a reference id that was already used is refused; the host's order numbers are unique per attempt.
- The refund list returns the `notes` stored on a refund, as an object, or as an empty array when there are none.
- A webhook carries `X-Razorpay-Signature`, the hex HMAC-SHA256 of the raw body made with the webhook secret, which is set apart
  in the Razorpay dashboard and differs from the API key secret.
- The webhook events the plugin handles are `payment_link.paid`, `payment_link.cancelled` and `payment_link.expired`.
- `customer.contact` is 8 to 14 characters long, the `+` prefix included. This comes from Razorpay's documentation and is still to be
  confirmed in test mode.

## Brand assets

The Razorpay name and logo belong to their owner and are used here only to identify the integration, unaltered. Both files come from razorpay.com: `razorpay-glyph.svg` is the plugin icon, and `razorpay-logo.svg` is the logo on the cover and the screenshots. Razorpay's own brand page is https://razorpay.com/newsroom/brand-assets/. The cover and the screenshots show the logo on a white panel, and the icon sits on a white square with rounded corners, so the navy mark stays visible on a dark theme.

## Security

- The key secret is a `Secret` setting, kept out of logs, exception messages and `ToString`.
- Responses from Razorpay are never copied into errors: a failure carries the operation, the HTTP status, Razorpay's error
  code and its short reason only. Razorpay's free text description is not read, not even to recognise an unknown id.
- Payment link and payment ids are escaped before they are put in a path.
- The one endpoint is the optional webhook. A call is accepted only with a valid signature under the webhook secret, compared in constant time, and is refused while no secret is set. The body is read only after the signature is checked, and the webhook never settles a payment.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
