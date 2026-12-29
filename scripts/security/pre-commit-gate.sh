#!/usr/bin/env bash
# Prismalia AAA Security, Privacy, IP & Unity Integrity Gate
# Runs both as a local Git pre-commit hook and in GitHub Actions CI (--ci mode).
set -euo pipefail

MODE="${1:---pre-commit}"
ERRORS=0

fail() {
  echo "❌ [SECURITY/IP GATE] $1" >&2
  ERRORS=$((ERRORS + 1))
}

# 1. Committer Email Privacy Check (local pre-commit mode)
if [ "$MODE" = "--pre-commit" ]; then
  EMAIL="$(git config --get user.email || true)"
  case "$EMAIL" in
    *@users.noreply.github.com) ;;
    *)
      fail "Git user.email ('$EMAIL') is not a GitHub noreply address. Set: git config user.email '241403648+omotimo@users.noreply.github.com'"
      ;;
  esac
fi

# Collect target files
if [ "$MODE" = "--ci" ]; then
  FILES="$(git ls-files)"
else
  FILES="$(git diff --cached --name-only --diff-filter=ACMR)"
fi

if [ -z "$FILES" ]; then
  exit 0
fi

# 2. Forbidden Paths & IP Redistribution Check
while IFS= read -r f; do
  [ -z "$f" ] && continue
  case "$f" in
    Assets/Vendor_NonRedist/*|*.keystore|*.jks|*.p12|*.pfx|*.ulf|*.alf|.env|.env.*)
      fail "Forbidden secret, license, or non-redistributable vendor file staged: $f"
      ;;
  esac
done <<< "$FILES"

# 3. Secret Pattern & CWE-502 Scan across tracked/staged text files
while IFS= read -r f; do
  [ -z "$f" ] && continue
  [ ! -f "$f" ] && continue
  case "$f" in
    scripts/security/pre-commit-gate.sh|SECURITY.md) continue ;;
  esac

  if grep -Eq '(AIza[0-9A-Za-z_-]{35}|gh[pousr]_[0-9A-Za-z]{36,}|sk-[0-9A-Za-z]{20,}|tsk_[0-9A-Za-z_-]{20,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|UNITY_LICENSE_SERIAL[[:space:]]*=[[:space:]]*SC-)' "$f" 2>/dev/null; then
    fail "Potential API key, token, or private key detected in: $f"
  fi

  case "$f" in
    *.cs)
      if grep -Eq 'BinaryFormatter|SoapFormatter|NetDataContractSerializer|TypeNameHandling\.(All|Auto|Objects|Arrays)' "$f"; then
        fail "Insecure deserialization API (CWE-502) detected in C# source: $f"
      fi
      ;;
    ProjectSettings/ProjectSettings.asset)
      if grep -Eq 'cloudProjectId:[[:space:]]*[0-9a-fA-F-]{8,}' "$f"; then
        fail "Unity Cloud cloudProjectId exposed in ProjectSettings.asset (must stay empty for public repo privacy)"
      fi
      ;;
  esac
done <<< "$FILES"

# 4. Unity .meta Pairing Check for Assets/
if [ -d "Assets" ]; then
  while IFS= read -r f; do
    [ -z "$f" ] && continue
    case "$f" in
      Assets/*)
        case "$f" in
          *.meta)
            TARGET="${f%.meta}"
            if [ ! -e "$TARGET" ]; then
              fail "Orphaned Unity .meta file without matching asset/folder: $f"
            fi
            ;;
          Assets/Captures/*|Assets/Vendor_NonRedist/*) ;;
          *)
            if [ -e "$f" ] && [ ! -f "${f}.meta" ] && [ "$MODE" = "--ci" ]; then
              fail "Missing Unity .meta file for tracked asset: $f"
            fi
            ;;
        esac
        ;;
    esac
  done <<< "$FILES"
fi

if [ "$ERRORS" -gt 0 ]; then
  echo "⛔ Gate failed with $ERRORS error(s). Commit/check aborted." >&2
  exit 1
fi

echo "✅ [SECURITY/IP GATE] All security, privacy, CWE-502, and IP redistribution checks passed."
