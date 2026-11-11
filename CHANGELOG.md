# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.1]

### Changed

- The plugin icon, the cover and the screenshots now show the official Razorpay logo from https://razorpay.com/newsroom/brand-assets/ instead of a drawn placeholder, unaltered and on a white panel.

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
