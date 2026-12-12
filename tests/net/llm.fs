\ llm.fs -- apps/lib/llm.fs against servers.py's made-up language model,
\ on the host-net build:  calcforth -q llm.fs   (run.sh runs it)
S" CalcLab" S" forth2012" WIFI-CONNECT THROW
REQUIRE apps/lib/llm.fs
S" http://test.lan:8080/v1/chat/completions" LLM-URL  S" made-up-model" LLM-MODEL
S" sk-wrong" LLM-KEY
S" Hello" LLM-ASK DUP .( wrong key: ) . LLM-ERROR$ TYPE CR 2DROP
S" sk-made-up" LLM-KEY  S" Answer briefly." LLM-SYSTEM
S\" Hello \"there\"" LLM-ASK .( first: ) . CR TYPE CR
S\" Caf\xE9?" LLM-ASK .( second: ) . CR TYPE CR
LLM-FORGET
S" Again" LLM-ASK .( after forgetting: ) . CR TYPE CR
S" http://test.lan:8080/api/chat" LLM-URL  0 0 LLM-KEY
S" Hi Ollama" LLM-ASK .( ollama: ) . CR TYPE CR
S" http://test.lan:8080/nothere/chat/completions" LLM-URL
S" Hi" LLM-ASK DUP .( not there: ) . LLM-ERROR$ TYPE CR 2DROP
LLM-FREE
