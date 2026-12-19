#!/bin/sh
# Network tests for CalcForth: the host-net build against local servers
# on a TAP interface.  Needs root (TAP device, ports 53, 123 and 443),
# openssl and python3 (with the cryptography package, for the SSH server).
#   tests/net/run.sh build/host-net/calcforth
set -e
FORTH=$(realpath "$1")
cd "$(dirname "$(realpath "$0")")"
WORK=$(mktemp -d)
cp ./*.py ./*.fs ../apps/update_check.py ../../tools/picocalc.py ../../tools/picocalc_mcp.py "$WORK"/
cp ../../examples/weather.fs ../../examples/selftest.fs ../../examples/hello-net.fs "$WORK"/
cp -r ../../apps "$WORK"/
cd "$WORK"
openssl req -x509 -newkey rsa:2048 -nodes -keyout server.key -out server.pem -days 30 \
    -subj "/CN=test.lan" -addext "subjectAltName=DNS:test.lan,DNS:assets.test,IP:10.77.0.1" 2>/dev/null
openssl req -x509 -newkey ec -pkeyopt ec_paramgen_curve:prime256v1 -nodes -keyout ec.key -out ec.pem \
    -days 30 -subj "/CN=test.lan" -addext "subjectAltName=DNS:test.lan" 2>/dev/null
python3 servers.py > servers.log 2>&1 &
SERVERS=$!
trap 'kill $SERVERS 2>/dev/null' EXIT
sleep 1
fails=0
check() { # name file pattern...
    name=$1; out=$2; shift 2
    for pat in "$@"; do
        if ! grep -q -- "$pat" "$out"; then echo "FAIL $name: missing \"$pat\""; fails=$((fails+1)); return; fi
    done
    echo "PASS $name"
}
"$FORTH" -q wifi_dns_ntp.fs < /dev/null > t1.out 2>&1 || true
check "Wi-Fi, DNS, ping, NTP" t1.out "-319 -320 0" "connected to CalcLab" "0 10.77.0.1" "^-311" "4 sent, 4 received" "^0 20"
"$FORTH" -q tcp_udp_http.fs < /dev/null > t2.out 2>&1 || true
check "TCP, UDP, HTTP" t2.out "> HELLO FORTH" "-312 0" "udp:321cba" "chunk two is longer" "query was a=1&b=two" "^-317 0" "^201" "204800 26112000"
check "redirects to a query, and to a path with a URL in its query" t2.out "query redirect followed: moved=yes" "query was next=https://x.test/y"
check "long addresses, as GitHub's" t2.out "long redirect followed, query of 1100 characters" "too long: -317 0" "long query: 612" "longer than any: -317 0"
if grep -q "CUT REDIRECT FOLLOWED" servers.log; then echo "FAIL a redirect cut short was followed"; fails=$((fails+1)); fi
"$FORTH" -q https_include.fs < /dev/null > t3.out 2>&1 || true
check "HTTPS, certificates, INCLUDE" t3.out "name=forth&x=1" "204800 26112000" "^-316" "Hello from the network" "^144" "HTTP status 404"
printf 'S" CalcLab" S" forth2012" WIFI-CONNECT THROW\nINCLUDE weather.fs\nS" 38.90" S" -77.04" LOCATION WEATHER\n' > w.fs
"$FORTH" -q w.fs < /dev/null > w.out 2>&1 || true
check "weather example" w.out "Weather at 38.90, -77.04" "humidity 87 %" "Rain"
python3 drive.py "$FORTH" > drive.out 2>&1 || true
check "telnet, TCP server, WGET, CURL" drive.out "23 passed, 0 failed"
python3 rejoin.py "$FORTH" > rejoin.out 2>&1 || true
check "rejoining a lost network" rejoin.out "rejoin PASS"
python3 terminal_drive.py "$FORTH" > term.out 2>&1 || true
check "the Terminal app over telnet and SSH" term.out "9 passed, 0 failed"
python3 ssh_check.py "$FORTH" > ssh.out 2>&1 || true
check "SSH: keys, ciphers, logging in, a shell" ssh.out "5 passed, 0 failed"
"$FORTH" -q mqtt.fs < /dev/null > mqtt.out 2>&1 || true
check "MQTT" mqtt.out "connect: 0" "subscribe: 0" "heard lab/one = hello over MQTT" "heard lab/kept = kept for you" "heard lab/big of 600" "up: -1" "up after: 0" "bad login: -1030 4 The user name or password was wrong" "good login: 0"
"$FORTH" -q smtp.fs < /dev/null > smtp.out 2>&1 || true
check "sending mail (SMTP over TLS)" smtp.out "wrong login: -1040 The server said: 535" "sent: 0" "no such person: -1040 The server said: 550"
check "the mail as it came" mail-2.eml "Subject: =?UTF-8?B?SGVsbG8gZnJvbSB0aGUgUGljb0NhbGMgY2Fmw6k=?=" "^\.\.a line with a dot first" "Content-Type: text/plain; charset=utf-8"
"$FORTH" -q llm.fs < /dev/null > llm.out 2>&1 || true
check "asking a language model" llm.out "wrong key: -1050 Incorrect API key provided" "You said \"Hello \"there\"\"." "Messages: 4, caf" "You said \"Again\"." "Ollama heard: Hi Ollama"
python3 apps_ui.py "$FORTH" > apps-ui.out 2>&1 || true
check "the AI chat, MQTT and Send mail programs" apps-ui.out "6 passed, 0 failed"
python3 sftp_check.py "$FORTH" > sftp.out 2>&1 || true
check "SFTP and SSH-EXEC" sftp.out "13 passed, 0 failed"
python3 sftp_ui.py "$FORTH" > sftp-ui.out 2>&1 || true
check "the SFTP program, with keys" sftp-ui.out "5 passed, 0 failed"
python3 sftpd_check.py "$FORTH" > sftpd.out 2>&1 || true
check "the SFTP server, with OpenSSH's sftp and scp" sftpd.out "13 passed, 0 failed"
python3 share_net.py "$FORTH" > share.out 2>&1 || true
check "sharing files over HTTP" share.out "share files: .* 0 failed"
python3 update_net.py "$FORTH" > update.out 2>&1 || true
check "updates over the air: ranges, redirects, certificates" update.out "update over the air: .* 0 failed"
"$FORTH" -q selftest-net.fs < /dev/null > st.out 2>&1 || true
check "self-test with the network" st.out " 0 failed"
echo "$fails failed"
[ $fails -eq 0 ]
