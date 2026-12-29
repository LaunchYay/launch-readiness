#!/bin/sh
# On its own: docker run --rm ghcr.io/launchyay/launch-readiness https://example.com
# In Woodpecker or Drone the settings of the step come in as PLUGIN_*.
if [ -z "$PLUGIN_URL" ]; then
  exec python3 /check_page.py "$@"
fi

python3 /check_page.py "$PLUGIN_URL" --links "${PLUGIN_LINKS:-25}"
status=$?

if [ "$status" != 0 ] && [ "$PLUGIN_FAIL" = "false" ]; then
  echo "The step goes on, because fail is false."
  exit 0
fi
exit "$status"
