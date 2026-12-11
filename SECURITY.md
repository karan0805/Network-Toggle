# Security Policy

## Reporting a vulnerability

Please don't report security problems in a public issue. Use **Report a vulnerability** on the repository's **Security** tab so the details stay private.

Include what you found, how to reproduce it, and which version you tested.

## Supported versions

Only the latest release receives security fixes.

## What the app can access

Network Toggle runs with administrator rights because Windows requires them to change network priorities. It only reads adapter details, changes interface metrics and IPv6 default routes, and stores the IPv6 gateways it removes under `HKLM\SOFTWARE\NetworkToggle` so it can put them back. It doesn't collect data.

Its only internet request is the update check, which asks GitHub for the latest release when the app starts and when you choose **Check for updates**. Like any web request, it shows GitHub your IP address, but it sends no details about you or your PC.

To find the connection in use, it asks Windows which route would reach `1.1.1.1`. This doesn't send any traffic to that address.
