DOTNET ?= dotnet
CONFIGURATION ?= Release
SOLUTION := src/CubePdf2Png.slnx
PROJECT := src/CubePdf2Png/CubePdf2Png.csproj
TEST_PROJECT := src/CubePdf2Png.Tests/CubePdf2Png.Tests.csproj
RUNSETTINGS := src/CubePdf2Png.Tests/coverlet.runsettings
COVERAGE_DIR ?= TestResults
NUPKG_DIR ?= nupkg
VERSION ?=
MIN_LINE_COVERAGE ?= 80
MIN_BRANCH_COVERAGE ?= 70

VERSION_ARG := $(if $(VERSION),-p:Version=$(VERSION),)

.DEFAULT_GOAL := help

.PHONY: help clean restore format-check build test test-unit test-integration test-scenario test-scenario-portable test-all coverage audit pack release-prep

help: ## 利用可能なターゲット一覧を表示
	@grep -E '^[a-zA-Z_-]+:.*?## ' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*?## "}; {printf "  %-22s %s\n", $$1, $$2}'

clean: ## ビルド成果物・テスト結果・nupkg ディレクトリを削除
	$(DOTNET) clean $(SOLUTION) --configuration $(CONFIGURATION)
	rm -rf $(NUPKG_DIR) $(COVERAGE_DIR)

restore: ## NuGet パッケージを復元
	$(DOTNET) restore $(SOLUTION)

format-check: restore ## コードフォーマットを検証
	$(DOTNET) format $(SOLUTION) --verify-no-changes --no-restore

build: restore ## ソリューションをビルド（決定論的ビルド・警告エラー化）
	$(DOTNET) build $(SOLUTION) --configuration $(CONFIGURATION) --no-restore -p:Deterministic=true

test: test-unit ## ユニットテストを実行（OS 非依存）

test-unit: build ## ユニットテストのみ実行（Category=Unit）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --filter "Category=Unit" --verbosity normal

test-integration: build ## インテグレーションテストを実行（Windows x64 必須）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --filter "Category=Integration" --verbosity normal

test-scenario-portable: build ## OS 非依存の CLI シナリオテストを実行（入力検証系）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --filter "Category=Scenario&Platform!=Windows" --verbosity normal

test-scenario: build ## 全シナリオテストを実行（Windows x64 必須）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --filter "Category=Scenario" --verbosity normal

test-all: build ## 全テスト（Unit / Integration / Scenario）を実行（Windows x64 必須）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --verbosity normal

coverage: build ## Unit + Integration のカバレッジを計測し閾値（行80%/分岐70%）を検証（Windows x64 必須）
	rm -rf $(COVERAGE_DIR)
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build \
		--filter "Category=Unit|Category=Integration" \
		--collect:"XPlat Code Coverage" \
		--settings $(RUNSETTINGS) \
		--results-directory $(COVERAGE_DIR)
	python3 -c 'import glob, sys, xml.etree.ElementTree as ET; \
		files = glob.glob("$(COVERAGE_DIR)/**/coverage.cobertura.xml", recursive=True); \
		assert files, "coverage.cobertura.xml not found"; \
		root = ET.parse(files[0]).getroot(); \
		line = float(root.attrib["line-rate"]) * 100; \
		branch = float(root.attrib["branch-rate"]) * 100; \
		print(f"Coverage: Line={line:.2f}% (min $(MIN_LINE_COVERAGE)%), Branch={branch:.2f}% (min $(MIN_BRANCH_COVERAGE)%)"); \
		sys.exit(0 if line >= $(MIN_LINE_COVERAGE) and branch >= $(MIN_BRANCH_COVERAGE) else 1)'

audit: ## 依存パッケージの脆弱性を監査（Critical / High が 1 件以上で失敗）
	$(DOTNET) list $(SOLUTION) package --vulnerable --include-transitive
	@$(DOTNET) list $(SOLUTION) package --vulnerable --include-transitive --format json | python3 -c 'import json, sys; \
		data = json.load(sys.stdin); \
		bad = [p["id"] + " " + p.get("resolvedVersion", "") + " (" + v["severity"] + ")" \
			for proj in data.get("projects", []) \
			for fw in proj.get("frameworks", []) \
			for section in ("topLevelPackages", "transitivePackages") \
			for p in fw.get(section, []) \
			for v in p.get("vulnerabilities", []) \
			if v.get("severity") in ("Critical", "High")]; \
		print("Critical/High vulnerabilities:", bad if bad else "None"); \
		sys.exit(1 if bad else 0)'

pack: ## NuGet パッケージ（.NET Tool）を生成（Windows x64 向け Native AOT 含む）
	rm -rf $(NUPKG_DIR)
	$(DOTNET) pack $(PROJECT) --configuration Release --no-restore --output $(NUPKG_DIR) -p:Deterministic=true -p:ContinuousIntegrationBuild=true $(VERSION_ARG)

release-prep: ## リリース準備を決定論的に実行（clean -> restore -> format-check -> build -> coverage -> test-scenario -> audit -> pack）
	$(MAKE) clean CONFIGURATION=Release DOTNET="$(DOTNET)" NUPKG_DIR="$(NUPKG_DIR)" COVERAGE_DIR="$(COVERAGE_DIR)"
	$(MAKE) restore DOTNET="$(DOTNET)"
	$(MAKE) format-check DOTNET="$(DOTNET)"
	$(MAKE) build CONFIGURATION=Release DOTNET="$(DOTNET)"
	$(MAKE) coverage CONFIGURATION=Release DOTNET="$(DOTNET)" COVERAGE_DIR="$(COVERAGE_DIR)"
	$(MAKE) test-scenario CONFIGURATION=Release DOTNET="$(DOTNET)"
	$(MAKE) audit DOTNET="$(DOTNET)"
	$(MAKE) pack DOTNET="$(DOTNET)" NUPKG_DIR="$(NUPKG_DIR)" VERSION="$(VERSION)"
