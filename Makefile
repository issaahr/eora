.DEFAULT_GOAL := help

PROJECT ?= eora
MODE ?= normal

ifeq ($(MODE),normal)
COMPOSE_FILES := -f docker-compose.yml
else ifeq ($(MODE),private)
COMPOSE_FILES := -f docker-compose.yml -f docker-compose.private.yml
else
$(error MODE deve ser normal ou private)
endif

COMPOSE = docker compose -p "$(PROJECT)" $(COMPOSE_FILES)
PRIVATE_COMPOSE = docker compose -p "$(PROJECT)" -f docker-compose.yml -f docker-compose.private.yml
TLS_DIR := env/private-tls
TLS_GENERATE = mkcert -cert-file "$(TLS_DIR)/localhost.crt" -key-file "$(TLS_DIR)/localhost.key" localhost
TLS_CA_ROOT = $(shell mkcert -CAROOT)

.PHONY: help normal private tls-local tls-renew tls-files tls-check stop logs create-user test-backend

help:
	@echo make normal
	@echo make private
	@echo make test-backend
	@echo make tls-local
	@echo make tls-renew
	@echo make stop MODE=normal
	@echo make logs MODE=private
	@echo make create-user MODE=private EORA_USERNAME=user

normal:
	docker compose -p "$(PROJECT)" -f docker-compose.yml config --quiet
	docker compose -p "$(PROJECT)" -f docker-compose.yml build backend frontend
	docker compose -p "$(PROJECT)" -f docker-compose.yml up -d --no-build --remove-orphans

# O Caddy precisa reiniciar para carregar o certificado renovado; só o proxy é recriado.
private:
	$(PRIVATE_COMPOSE) config --quiet
	$(MAKE) tls-local
	$(PRIVATE_COMPOSE) build backend frontend
	$(PRIVATE_COMPOSE) up -d --no-build --remove-orphans postgres migrations backend
	$(PRIVATE_COMPOSE) up -d --no-build --no-deps --force-recreate frontend

tls-local:
	mkcert -install
	$(MAKE) tls-files
	$(MAKE) tls-check

tls-renew:
	mkcert -install
	$(MAKE) "$(TLS_DIR)"
	$(TLS_GENERATE)
	$(MAKE) tls-check
	@echo Execute make private para aplicar o certificado renovado.

tls-files: $(TLS_DIR)/localhost.crt $(TLS_DIR)/localhost.key

# Os dois arquivos formam um par: se um faltar, gere ambos na mesma chamada.
$(TLS_DIR)/localhost.crt $(TLS_DIR)/localhost.key &: | $(TLS_DIR)
	$(TLS_GENERATE)

$(TLS_DIR):
	mkdir "$(TLS_DIR)"

tls-check:
	docker run --rm --network none --mount "type=bind,source=$(CURDIR)/$(TLS_DIR),target=/tls,readonly" --mount "type=bind,source=$(TLS_CA_ROOT)/rootCA.pem,target=/ca.pem,readonly" --mount "type=bind,source=$(CURDIR)/scripts/private-local/verify-tls.mjs,target=/verify-tls.mjs,readonly" node:22-alpine node /verify-tls.mjs

stop:
	$(COMPOSE) stop

logs:
	$(COMPOSE) logs --follow --tail 100

create-user:
	$(if $(strip $(EORA_USERNAME)),,$(error Informe EORA_USERNAME. Exemplo: make create-user MODE=private EORA_USERNAME=user))
	$(COMPOSE) exec backend dotnet Eora.Api.dll --create-user "$(EORA_USERNAME)"

test-backend:
	dotnet run --project tools/Eora.BackendTestRunner --configuration Release -- --repo-root "$(CURDIR)"
