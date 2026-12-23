# Security Policy

## Supported Versions

We are actively trying to provide security updates for newer versions of the project.

## Reporting a Vulnerability

We take the security of Beskar.Localization seriously. If you discover a potential security vulnerability, please do not disclose it publicly via GitHub issues. Instead, follow this process:

1. **Private Report:** Submit a private vulnerability report via [GitHub Security Advisories](https://github.com/Beskar-Libraries/Beskar.Localization/security/advisories/new).
2. **Details to Include:**
   * A description of the issue.
   * Potential impact.
   * Steps to reproduce or a Proof of Concept (PoC).
3. **Response Time:** You can expect an acknowledgment of your report within 48-72 hours.

## Best Practices for Users

When using **Beskar.Localization** in your C# projects, we recommend:
* Running the Roslyn source generator within a controlled build environment with `MissingKeySeverity = Error`.
* Passing `TextEscapeMode.Html` / `TextEscapeMode.HtmlAttribute` (or using `Beskar.Localization.Pages` `HtmlEscapedLocalizationWriter`) whenever interpolating untrusted user values into HTML output.
* Keeping bounded capacities configured on `InMemoryLocalizationOverrideProvider` when accepting dynamic per-tenant wording overrides.
* Regularly updating to the latest version to receive security and CLDR plural rule updates.

---
*Thank you for helping keep Beskar.Localization secure.*
