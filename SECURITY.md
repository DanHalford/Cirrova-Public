# Security policy

## Reporting a vulnerability

Please **do not** report security vulnerabilities through public GitHub issues, discussions or pull requests.

Report them privately through GitHub's private vulnerability reporting: open the repository's **Security** tab and choose **Report a vulnerability**.

Please include:

- a description of the issue and its impact;
- steps to reproduce, or a proof of concept;
- the affected version or commit.

You should receive an acknowledgement within a few days. Once the issue is confirmed, a fix will be prepared and released, and you will be credited in the release notes unless you prefer otherwise.

## Supported versions

Security fixes are made on the latest release and the `main` branch only.

## Hardening your installation

Cirrova stores credentials for the Azure tenants it monitors. When self-hosting:

- serve it over HTTPS only, behind a reverse proxy you keep patched;
- use a strong, unique JWT signing key and database password, supplied through environment variables or a secrets store rather than committed files;
- back up the database, which also holds the data-protection keys that encrypt stored secrets;
- grant the Azure service principals you connect read-only access (the Reader role on the subscriptions you want to monitor) and nothing more.
