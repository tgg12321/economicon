#!/usr/bin/env bash
# SPDX-License-Identifier: AGPL-3.0-only
#
# Says where a test program crashed on the Linux runner. A test host that dies in native code leaves a line
# such as "realloc(): invalid pointer" and nothing else (run 51820366513), and the machine is gone afterwards.
#
#   bash .github/crash-stacks.sh watch     before the gate: keeps the memory of a test host that crashes
#   bash .github/crash-stacks.sh report    after a red gate: prints the stack of every thread of each one kept
#
# Only a test host's memory is kept, and of two of them at most: the programs the tests crash on purpose are
# many, and each one's memory is hundreds of megabytes.
set -euo pipefail

kept=/tmp/crashed-test-hosts

case "${1:-}" in
  watch)
    mkdir -p "$kept"
    sudo tee /usr/local/bin/keep-crashed-test-host > /dev/null <<KEEP
#!/bin/bash
if tr '\0' ' ' < "/proc/\$1/cmdline" | grep -q testhost && [ "\$(ls "$kept" | wc -l)" -lt 2 ]; then
  cat > "$kept/\$1.core"
  chmod a+r "$kept/\$1.core"
fi
KEEP
    sudo chmod +x /usr/local/bin/keep-crashed-test-host
    # A pattern that starts with a bar is a program the kernel hands the memory to, whatever the size limit.
    sudo sysctl -w 'kernel.core_pattern=|/usr/local/bin/keep-crashed-test-host %P'
    ;;
  report)
    shopt -s nullglob
    cores=("$kept"/*.core)
    if [ "${#cores[@]}" -eq 0 ]; then
      echo "No test host crashed."
      exit 0
    fi

    command -v gdb > /dev/null || sudo apt-get install --yes --no-install-recommends gdb
    for core in "${cores[@]}"; do
      echo "== a test host crashed: $core"
      gdb -batch -nx -ex 'set pagination off' -ex 'bt 60' -ex 'info sharedlibrary' -ex 'thread apply all bt 25' \
        "$(command -v dotnet)" "$core" 2>&1 | head -n 1500
    done
    ;;
  *)
    echo "usage: crash-stacks.sh watch|report" >&2
    exit 2
    ;;
esac
