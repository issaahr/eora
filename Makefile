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

.PHONY: help normal private stop logs create-user

help:
	@echo make normal
	@echo make private
	@echo make stop MODE=normal
	@echo make logs MODE=private
	@echo make create-user MODE=private EORA_USERNAME=user

normal:
	docker compose -p "$(PROJECT)" -f docker-compose.yml config --quiet
	docker compose -p "$(PROJECT)" -f docker-compose.yml build backend frontend
	docker compose -p "$(PROJECT)" -f docker-compose.yml up -d --no-build --remove-orphans

private:
	docker compose -p "$(PROJECT)" -f docker-compose.yml -f docker-compose.private.yml config --quiet
	docker compose -p "$(PROJECT)" -f docker-compose.yml -f docker-compose.private.yml build backend frontend
	docker compose -p "$(PROJECT)" -f docker-compose.yml -f docker-compose.private.yml up -d --no-build --remove-orphans

stop:
	$(COMPOSE) stop

logs:
	$(COMPOSE) logs --follow --tail 100

create-user:
	$(if $(strip $(EORA_USERNAME)),,$(error Informe EORA_USERNAME. Exemplo: make create-user MODE=private EORA_USERNAME=user))
	$(COMPOSE) exec backend dotnet Eora.Api.dll --create-user "$(EORA_USERNAME)"
