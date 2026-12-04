# Security policy

## Supported versions

Until `1.0.0`, only the **latest released version** receives security fixes. Upgrade to it before reporting, if you can.

## Reporting a vulnerability

**Don't open a public issue.** Report it privately by e-mail to [contact@digihaven.fr](mailto:contact@digihaven.fr),
with `[SECURITY] Digihaven.Library.FeatureGate` in the subject, and include:

- the affected version(s);
- a description of the vulnerability and its impact;
- the steps or the code to reproduce it, and your configuration without secrets;
- whether you want to be credited when the fix is published.

You will receive an acknowledgement, then updates until the issue is resolved. Once a fix is released, the vulnerability
is described in the release notes, and you are credited if you wish.

## Scope

Typical examples of what to report:

- a remote payload (HTTP body or database value) that can crash the application, bypass validation, or execute
  unintended code;
- a way to make `Remote:Key` change the SQL executed by the `Database` source, or the URL requested by the `Http`
  source, beyond its own key;
- secrets, such as connection strings or tokens, written to logs or exception messages by the library.

The `FeatureGate` configuration itself (appsettings, `Database:Query`, `Http:BaseUrl`, the registered handlers) is
**trusted**: anyone who can change it already controls the application.
