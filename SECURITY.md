# Security Policy & Hardening Architecture (`SECURITY.md`)

Prismalia is developed as a **public commercial-grade Unity 6 portfolio repository**. Security, privacy, and supply-chain integrity are enforced from the initial commit.

## 1. Repository & Secret Hygiene

* **Zero Secrets in Source Control**: API keys (Gemini API, Tripo 3D, cloud services), personal access tokens, signing keystores (`.keystore`, `.p12`), and license serials are strictly forbidden in tracked files and must reside exclusively in OS keychains or environment variables.
* **Cloud Identifier Isolation (`--no-cloud`)**: `ProjectSettings/ProjectSettings.asset` is explicitly unlinked from Unity Cloud so personal `organizationId` and `cloudProjectId` identifiers are never exposed publicly.
* **Committer Privacy Protection**: Repository-local Git author configuration enforces GitHub's official `@users.noreply.github.com` address to prevent personal email harvesting from public commit logs.
* **Automated Pre-Commit & CI Gate**: `scripts/security/pre-commit-gate.sh` and `.github/workflows/ci-quality-gate.yml` scan every commit and pull request for:
  1. High-risk token/key patterns (`AIza*`, `ghp_*`, `sk-*`, `tsk_*`, PEM private keys).
  2. Unity Cloud ID leaks in `ProjectSettings/`.
  3. Missing or orphaned Unity `.meta` files.
  4. Non-redistributable vendor directory leaks (`Assets/Vendor_NonRedist/`).
  5. Large binary files bypassing Git LFS (>10 MB).

## 2. Runtime & Save-Data Security

* **CWE-502 Insecure Deserialization Prevention**: `BinaryFormatter`, `SoapFormatter`, `NetDataContractSerializer`, and untyped polymorphic JSON type-name handling (`TypeNameHandling.All/Auto`) are banned across all assemblies and checked statically in CI.
* **Validated Save Envelopes (`Prismalia.Core.Persistence`)**:
  * Save payloads use explicit, versioned, schema-constrained DTOs.
  * Every deserialized floating-point or incremental `BigDouble` value is validated against `NaN`, `Infinity`, negative underflow, and domain bounds before entering gameplay state.
  * File paths are canonicalized within `Application.persistentDataPath` with directory-traversal rejection (`..` and rooted path segments rejected).
  * Save envelopes carry a SHA-256 structural integrity digest to detect corrupted or truncated writes cleanly and fall back to backup slots without crashing.

## 3. Reporting a Vulnerability

If you discover a security issue in this repository, please open a GitHub Security Advisory via the repository's **Security > Advisories** tab rather than posting exploit details in a public issue.
