#!/bin/bash
# run_applet.sh <script> [key=value ...]
# Runs the Java pool applet (compiled classes in $RIG/javaclient, AppletHost in $RIG/host) under the X display
# $DISPLAY (default :99), signed in through the YPool server, feeding it a command script (see AppletHost.java).
# Override the defaults with environment variables.
HERE=$(cd "$(dirname "$0")" && pwd)
ROOT=$(cd "$HERE/../.." && pwd)
RIG=${RIG:-$ROOT/tools/ui-reference/rig}
# The legacy Java repo (ygames; newyahoo/ holds the dictionaries).
REPO=${YPOOL_LEGACY_REPO:-$(dirname "$ROOT")/ygames}
SERVER_PORT=${SERVER_PORT:-12998}
WEB=${WEB:-http://127.0.0.1:5080}
P="host=127.0.0.1 port=$SERVER_PORT uselogin=0 room=beginner_lounge label=Beginner_Lounge yport=beginner_lounge page_title=Yahoo_Pool ldict_url=yog/y/po/us-ti.ldict update=1 login_url=$WEB/applet/login register_url=$WEB/applet/register change_password_url=$WEB/applet/change-password"
cd "$REPO/newyahoo"
DISPLAY=${DISPLAY:-:99} FONTCONFIG_FILE=$HERE/fonts.conf timeout ${TIMEOUT:-120} java -cp "$RIG/javaclient:$RIG/host" AppletHost "$REPO/newyahoo/" $P "${@:2}" < "$1" 2>&1 | grep -v Picked
