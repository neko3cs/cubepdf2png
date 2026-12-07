# テスト計画

## テストスコープ

### 検証対象

- コマンドライン引数の検証ロジック（引数個数、PDF ファイル存在、拡張子判定、出力先ディレクトリ存在、評価順序）
- 出力 PNG ファイルパスの導出ロジック
- `Worker` と `Cube.Pdf.Converter` を結合した PDF から PNG への変換処理（単一ページ PDF、複数ページ PDF の先頭ページ出力、同名ファイル上書き、破損 PDF 等の異常系）
- `convertpdf2png` CLI としてのエンドツーエンド実行、出力ログ、終了コード、および `.NET Tool` パッケージ生成（`dotnet pack`）

### 対象外

- `Cube.Pdf.Converter`（Ghostscript）内部の PDF 描画アルゴリズムや細部レンダリング品質（外部ライブラリの責務であり、本プロジェクトでは有効な PNG ファイルの生成と解像度・ページ出力仕様の確認に留める）
- macOS / Linux 環境での変換実行（[requirements.md のスコープ外](requirements.md#スコープ外) のため）

## テストレベルと使用ツール

| 検証対象の設計文書 | 検証レベル | 担保範囲 | 使用ツール・手段 |
| :--- | :--- | :--- | :--- |
| `requirements.md`（業務要件） | シナリオテスト | ビルド済み `convertpdf2png` 実行ファイルを外部プロセスとして起動し、正常系・異常系の利用手順を通しで検証する | `xUnit`（`System.Diagnostics.Process` による CLI 起動） |
| `requirements.md`（業務要件） | 受け入れテスト | `.NET Tool` のインストールから実 PDF の変換、生成 PNG の目視確認まで、人を含む業務全体を確認する | Windows x64 環境での手動実行および目視確認（GO / NO-GO は人が判断） |
| `requirements.md`（非機能要件） | 非機能検証 | オフライン実行、入力 PDF 非変更、Windows x64 ビルド・パッケージングの達成を確認する | Windows x64 環境での自動テストおよびビルド確認 |
| `specification.md` | インテグレーションテスト | `Worker` と本物の `Cube.Pdf.Converter`・ローカルファイルシステムを結合し、業務ルール・入出力仕様・エラー通知仕様をブラックボックス検証する | `xUnit`（`dotnet test`） |
| `architecture.md` | 構造による強制とレビュー | コンパイル時制約（Null 許容、警告エラー化、AOT 互換性アナライザー）と、層間の依存方向・不変条件の照合 | `dotnet build`（`TreatWarningsAsErrors=true`）、PR レビュー |
| 詳細設計（コード） | ユニットテスト | `CommandLineArgs` の引数検証や出力パス組み立てなど、変換エンジンに依存しない純粋ロジックを検証する | `xUnit`（`dotnet test`） |
| ユニットテスト自体の妥当性 | レビュー・カバレッジ確認 | テストが仕様の境界値・異常系を押さえているかを確認する | PR レビュー、`coverlet.collector` |

## テスト環境と外部境界

### 実行環境ごとの役割

- **ローカル開発環境**: フォーマットチェック、Lint・ビルド、ユニットテストを実行する。Windows x64 端末ではインテグレーションテストおよびシナリオテストも実行する。
- **CI 環境（GitHub Actions `windows-latest` 想定）**: Windows x64 ランナー上で、品質ゲートの採用項目（フォーマット、Lint・ビルド、ユニットテスト、インテグレーションテスト、シナリオテスト、脆弱性監査）を一括実行する。

### テストデータと外部境界

- **テスト用 PDF フィクスチャ**: テストプロジェクト配下に最小サイズの検証用 PDF（単一ページ PDF、2 ページ以上の複数ページ PDF、破損した不正ファイル）を配置する。
- **一時ディレクトリ**: テスト実行ごとに一意な一時ディレクトリを作成して出力先に指定し、テスト終了後に削除してテスト間の干渉を防ぐ。
- **外部境界とテストダブルの方針**: 外部ネットワークサービスは存在しない。ローカルファイルシステムおよび `Cube.Pdf.Converter` はインテグレーションテスト・シナリオテストにおいて本物を使用し、システム境界の内側をテストダブルで代替しない。資格情報が必要な外部接続テストは存在しない。

## 品質ゲートと基準

| 順 | 検証の種類 | 採否 | ツール・コマンド・指標と閾値・正本の場所（または対象外の理由） |
| :--- | :--- | :--- | :--- |
| 1 | フォーマット | 採用 | ツール: `dotnet format src/CubePdf2Png.slnx --verify-no-changes`（`make format-check`）。基準: フォーマット違反 0 件。正本: `.editorconfig` は置かず、**.NET SDK 標準ルール**で運用する。実行定義は `Makefile` および `.github/workflows/quality.yml`。 |
| 2 | Lint（型チェック・ビルドを含む） | 採用 | ツール: `dotnet build src/CubePdf2Png.slnx -c Release`（`make build`。.NET SDK 標準アナライザー、`Nullable=enable` による Null 許容型チェック、AOT 互換性アナライザーを含む）。警告は `TreatWarningsAsErrors=true` によりエラー化される。基準: 警告・エラー 0 件。正本: `src/Directory.Build.props`（警告エラー化）、`src/CubePdf2Png/CubePdf2Png.csproj`、`Makefile`、`.github/workflows/quality.yml`。 |
| 3 | ユニットテスト | 採用 | ツール: `xUnit`（`dotnet test`、`Category=Unit`）+ `coverlet.collector`。基準: 全件合格。カバレッジはインテグレーションテストと合算して計測し、行カバレッジ 80% 以上・分岐カバレッジ 70% 以上（`make coverage` / `quality.yml` の閾値検証ステップ）。除外対象: `Program.cs` のホスト起動ブートストラップ。正本: `src/CubePdf2Png.Tests/coverlet.runsettings`（`Program.cs` 除外設定）、`Makefile`、`.github/workflows/quality.yml`。 |
| 4 | インテグレーションテスト | 採用 | ツール: `xUnit`（Windows x64 環境で `dotnet test`、`Category=Integration`）。基準: 全件合格。カバレッジはユニットテストと合算して計測し、閾値はゲート 3 と同一（`make coverage` / `quality.yml`）。正本: `src/CubePdf2Png.Tests/coverlet.runsettings`、`Makefile`、`.github/workflows/quality.yml`。 |
| 5 | シナリオテスト | 採用 | ツール: `xUnit` からビルド済み `convertpdf2png` 実行ファイルを起動（Windows x64 環境）。基準: 全件合格。カバレッジ計測対象外。正本: テストプロジェクトおよび CI ワークフロー。 |
| 6 | ミューテーションテスト | 対象外 | 理由: 独自ロジックの規模が小さく（主に入力検証と出力パス導出）、変換本体は外部ライブラリ（`Cube.Pdf.Converter`）へ委譲しているため、Stryker.NET 等の導入・実行コストに対して検出できる欠陥の増加が見合わない。独自ロジックが拡大した段階で再検討する。 |
| 7 | セキュリティ検証（静的解析・依存ライブラリの脆弱性監査・Sanitizer） | 採用（静的解析・脆弱性監査）／対象外（Sanitizer） | **依存ライブラリの脆弱性監査**: `dotnet list src/CubePdf2Png.slnx package --vulnerable --include-transitive`（`make audit`）。重大度ポリシー: Critical / High が 1 件以上あれば不合格、Moderate / Low はトリアージ対象。ビルド時の NuGet 監査（`NuGetAudit=true`）では High（`NU1903`）・Critical（`NU1904`）をエラー化し、Moderate（`NU1902`）・Low（`NU1901`）は警告のまま維持する。承認済み例外は理由と期限を明記して管理する。正本: `src/Directory.Build.props`、`Makefile`、`.github/workflows/quality.yml`。<br>**静的解析**: Lint に含まれる .NET SDK 標準セキュリティアナライザー（`CAxxxx`）で警告 0 件。<br>**Sanitizer**: 対象外（理由: マネージド C# / .NET コードで構成されており、C/C++ 向けメモリ Sanitizer の適用対象ではない。ネイティブ Ghostscript 層は依存パッケージ更新で追従する）。 |

## 終了条件

### 実装 PR を Ready for review にするための条件

- 品質ゲートで採用したすべての検証（フォーマット、Lint・ビルド、ユニットテスト、インテグレーションテスト、シナリオテスト、セキュリティ検証）が合格していること。
- `architecture.md` に定めた責務分担・依存方向・共通実装規約に違反していないこと。
- 実行環境や未整備基盤の制約により実行できなかった検証がある場合は、未確認項目と理由を PR 本文へ明記していること。

### 人の受け入れテストへ渡す条件

- 実装 PR の自動検証およびコードレビューが完了していること。
- Windows x64 環境で `convertpdf2png` のインストールまたはビルド済み実行ファイルによる変換結果（コンソール出力ログおよび出力 PNG ファイル）が確認可能な状態であること。

## 重点リスクと検証限界

### 重点リスク

- **引数検証の境界条件と終了コード**: 拡張子判定の大文字・小文字区別（`.PDF` が拒否される）や、入力エラー時に終了コード `0` で終了する挙動により、呼び出し元スクリプトが失敗を検知できないリスクがある。
- **既存 PNG ファイルの無条件上書き**: 出力先に同名の PNG ファイルが存在する場合に確認なしで上書きされるため、既存ファイル消失のリスクがある。
- **Native AOT / 単一ファイル設定と `.NET Tool`・依存ライブラリの互換性**: `PublishAot=true`、`PublishSingleFile=true`、`PackAsTool=true` の併用、および `Microsoft.Extensions.Hosting` / `Cube.Pdf.Converter` との AOT・ネイティブ DLL 読み込み互換性が崩れるリスクがある。

### 検証限界と補完方針

- **品質ゲート基盤の整備状況**: テストプロジェクト（`src/CubePdf2Png.Tests`）、ローカル実行用の `Makefile`、`src/Directory.Build.props`、および PR / `main` への push を契機に `windows-latest` で品質ゲートを一括実行する `.github/workflows/quality.yml` が整備済みである。フォーマットは `.editorconfig` を置かず .NET SDK 標準ルールで検証する。ミューテーションテストと Sanitizer は対象外であり、画像の視覚品質は下記のとおり受け入れテストの目視確認で補完する。
- **OS 依存による実行制約**: `Cube.Pdf.Converter` が Windows x64 依存のため、macOS / Linux 環境ではインテグレーションテストおよびシナリオテストを実行できない。CI の `windows-latest` ランナー上で必ず実行することで担保する。
- **画像描画品質の自動判定限界**: 自動テストでは PNG ファイルの生成・サイズ・ヘッダ・解像度メタデータの検証に留まり、フォント代替やレイアウト崩れなどの視覚品質は完全には検出できない。代表的な PDF を用いた受け入れテストの目視確認で補完する。
