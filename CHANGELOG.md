# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0]

### Added

- More than one currency per install. The new `Additional currencies` setting (`extra_currencies`, three letter codes separated by commas) lists further currencies besides the default one. The plugin accepts an invoice in any of them, and each payment link is created in the currency of its own invoice (`PaymentInstruction.Currency`, `Hostpanel.Sdk` 3.19.0). A host that sends no currency still gets the default one.
- `IPaymentRefundStatePlugin`: a refund Razorpay accepts as `pending` is reported as pending and read again through `GET /v1/refunds/{id}` until it is `processed` or `failed`. A retry under the same refund id still returns the first refund.

### Changed

- Built on `Hostpanel.Sdk` 3.19.0 (`sdkPackageVersion` 3.19.0). `minHostVersion` is 0.12.0.
- The README lists what the plugin does not do and why: capture of authorized payments (the link lists captured payments only), saved cards and UPI Autopay (the SDK stored credential contract carries no payer phone number or mandate terms), GST invoice data, a return-address signature check, UPI-only links and extra webhook events.

### Added

- Tests for the host's currency check (`AcceptsCurrency`) and for a partial refund.
- The README explains why the plugin uses Payment Links and not the Orders API.

## [1.3.0]

### Added

- A refund goes straight to the payment the host names in the refund instruction's transaction id, without reading the payment link first. A record with no transaction id still reads the link, so an older payment refunds as before.
- The payer's name and phone number, when the host knows them, prefill the customer of the payment link next to the e-mail address. The phone number is sent only as a plus and digits of the length Razorpay documents; any other shape is left out.
- An optional webhook. The new `Webhook secret` setting, the `endpoints` capability and the callback route `/webhook` let Razorpay tell the host about `payment_link.paid`, `payment_link.expired` and `payment_link.cancelled`. The signature is checked on the raw body, every call is refused while no secret is set, and a verified event only asks the host to read the payment link, so nothing is settled from the webhook itself. Polling still settles payments without it.

### Changed

- `minHostVersion` is 0.8.0, because the plugin now reads members added in `Hostpanel.Sdk` 3.11.0.
- The README lists the instruction fields a payment link has no place for and so are not used.

## [1.2.0]

### Changed

- Built on `Hostpanel.Sdk` 3.11.0. `minHostVersion` is unchanged. Nothing else in the plugin changes: it passes amounts through as the host's minor units for two decimal currencies, so it has no conversion of its own to replace, and it really implements the refund overload without a refund id, so that stays.

## [1.1.0] - 2026-11-20

### Added

- Payment links now carry `expire_by`, seven days after they are created, so an unpaid link stops being payable. The host opens a new link for every attempt.
- `IPaymentCancelPlugin`: an unpaid link is cancelled through `POST /v1/payment_links/{id}/cancel`. The link is read first, so a link that is already cancelled or expired answers already cancelled, and a link that holds a payment or has an unknown status answers not cancellable without any call to cancel it.
- The payer's e-mail address, when the host sends one, prefills `customer.email` on the payment link. Razorpay is not asked to notify the customer.

### Changed

- An unknown payment link id is recognised by a `404`, or by a `400` with the error code `BAD_REQUEST_ERROR` and the field `id`. The free text description of the error is no longer read.
- The README says that automatic capture must be on for the account, because only a captured payment counts as paid, and that the payment language and the customer reference of the instruction are not used.

### Removed

- `RazorpayCurrencies.All`, which only the tests used. The currency tests now check every offered currency by its code, and the manifest test checks that every offered option is a currency the code can charge in.

## [1.0.3]

### Changed

- Calls to Razorpay go through the SDK `PluginHttp` helper (`Hostpanel.Sdk` 3.7.0): the deadline, the wrapping of a refused or dropped connection, the check of the final host and a size limit of 1 MiB on the answer body replace the hand-written versions. A transport fault arrives as `PluginHttpException` with `PluginHttpFault.Transport` and is mapped to `RazorpayApiException` in one place, without the address or the cause.
- The `Hostpanel.Sdk` pin moves from 3.5.0 to 3.7.0.

### Added

- Tests for a broken connection, an oversized answer and `PluginHttpContract.AssertRedirectIsNotFollowedAsync`.

## [1.0.2]

### Removed

- The webhook endpoint, the `endpoints` capability, the `api.callbacks` route and the `webhook_secret` setting. A webhook only verified a signature and recorded event ids nothing read, so it was dead code: payments settle through the host's polling of `GetStatusAsync`. Settings saved under `webhook_secret` are ignored.

### Fixed

- Status words are read by exact member name only. A comma separated list, a number or a word with spaces was combined by `Enum.TryParse` into the value of another member, so a malformed word could read as a different status. Anything but letters and underscores now reads as unknown.

## [1.0.1]

### Changed

- The plugin icon is now the official Razorpay glyph and the cover and screenshots show the official Razorpay logo, both from razorpay.com, instead of a drawn placeholder. The icon sits on a white rounded square so the navy mark stays visible on a dark theme. In the images the logo sits on a white panel on the cover and the hero image, on the white card in the settings image, and on the light blue option card in the checkout image. The settings image no longer has its Save button over the Currency field.

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- Razorpay payment gateway plugin built against `Hostpanel.Sdk` 3.5.0, manifest version 2, published by Innovayse.
- Payments through Razorpay payment links: the payer is redirected to the hosted page, the link is never partially payable and
  the payer returns to the host's address.
- Status read from the link and its captured payment, reported to the host with the payment id, the amount and the currency.
- Full and partial refunds of the captured payment. The host's refund id is stored in the refund's notes, so a retried refund
  returns the first refund instead of making a second one.
- Webhook delivery verification with the `X-Razorpay-Signature` HMAC SHA-256 over the raw body, redelivery dropped, plain
  text `200` or `400`. The callback route is `/api/plugins/razorpay/callback/webhook`.
- Typed settings: key id, key secret (secret), webhook secret (secret) and currency, with English, Russian and Armenian texts.
- Unit tests over a fake HTTP handler, a layer architecture test, `ci.yml` and a signed `release.yml`.
