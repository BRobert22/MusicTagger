# Music Tagger 🎵

Ferramenta em .NET para organização automática de bibliotecas musicais, atualizando metadados (tags ID3) de arquivos de áudio a partir de uma planilha Excel e baixando capas de álbuns da iTunes API.

## 📖 Sobre o Projeto

Este projeto foi criado para facilitar a organização de bibliotecas musicais pessoais, permitindo que você:

- **Atualize metadados** de forma massiva (título, artista, álbum, gênero, ano)
- **Baixe capas de álbuns** automaticamente da iTunes API
- **Organize arquivos** movendo-os para uma pasta após processamento
- **Faça correspondência inteligente** entre arquivos e metadados, lidando com variações nos nomes

### 🎧 Compatibilidade com Spotify

A planilha de metadados é totalmente compatível com os **dados pessoais exportados do Spotify**!

Você pode baixar seus dados do Spotify em: [Configurações de Privacidade do Spotify](https://www.spotify.com/account/privacy/) → "Baixar seus dados". O arquivo exportado inclui um arquivo Excel/JSON com todo seu histórico de músicas, que pode ser usado diretamente nesta ferramenta.

## ✨ Funcionalidades

### 1. Edição de Metadados (Tags ID3)
- Atualização massiva de tags a partir de planilha Excel
- Download automático de capas de álbuns
- Correspondência inteligente entre arquivos e metadados

### 2. Normalização de Loudness (LUFS)
- Normalização de volume percebido usando padrão LUFS
- Suporte a 1-pass (rápido) e 2-pass (preciso)
- Detecção e skip de arquivos já normalizados
- Progress tracking com ETA

## 📋 Requisitos

### Para Edição de Metadados
- **.NET SDK 9.0** ou superior ([Download](https://dotnet.microsoft.com/download))
- Arquivos de áudio nos formatos: **M4A, AAC, MP4, MP3**
- Planilha Excel (.xlsx) com os metadados das músicas

### Para Normalização de Loudness
- **.NET SDK 9.0** ou superior
- **FFmpeg** instalado e disponível no PATH ([Download](https://ffmpeg.org))
- Arquivos de áudio nos formatos: **M4A, MP3**

## 📊 Estrutura da Planilha

A planilha deve ter uma linha de cabeçalho (linha 1) com os nomes das colunas. O script reconhece automaticamente os seguintes nomes de colunas (em português ou inglês):

### Colunas Suportadas

| Campo | Nomes de Coluna Aceitos |
|-------|------------------------|
| **Título** (obrigatório) | titulo, título, title, nome |
| **Artista** | artista, artist, artists |
| **Álbum** | album, álbum |
| **Gênero** | genero, gênero, genre |
| **Ano** | ano, year, data, release date, release |

### Exemplo de Planilha

```
| Título           | Artista      | Álbum        | Gênero | Ano  |
|------------------|--------------|--------------|--------|------|
| Imagine          | John Lennon  | Imagine      | Rock   | 1971 |
| Bohemian Rhapsody| Queen        | A Night at..| Rock   | 1975 |
```

## Instalação

1. Certifique-se de ter o .NET SDK instalado:
   ```bash
   dotnet --version
   ```

2. Navegue até a pasta do projeto:
   ```bash
   cd MusicTagger
   ```

3. Restaure os pacotes NuGet:
   ```bash
   dotnet restore
   ```

4. Compile o projeto:
   ```bash
   dotnet build
   ```

## 🚀 Uso

### Modo 1: Edição de Metadados

#### Sintaxe

```bash
dotnet run -- <caminho-planilha.xlsx> <pasta-musicas> [opções]
```

#### Opções

- `--dry-run` - Simula as mudanças sem modificar os arquivos (modo teste)
- `--download-artwork` - Baixa capas de álbuns automaticamente da iTunes API

#### Exemplos

1. **Atualizar apenas metadados (sem capas):**
   ```bash
   dotnet run -- "C:\Musicas\metadata.xlsx" "C:\Musicas"
   ```

2. **Atualizar metadados + baixar capas:**
   ```bash
   dotnet run -- "C:\Musicas\metadata.xlsx" "C:\Musicas" --download-artwork
   ```

3. **Modo dry-run (testar sem modificar):**
   ```bash
   dotnet run -- "C:\Musicas\metadata.xlsx" "C:\Musicas" --dry-run
   ```

### Modo 2: Normalização de Loudness (LUFS)

#### Sintaxe

```bash
dotnet run -- normalize-loudness <pasta-musicas> [opções]
```

#### Opções

- `--lufs <valor>`: LUFS alvo (padrão: -14)
  - `-14`: Spotify, Apple Music (recomendado)
  - `-16`: YouTube
  - `-13`: DJ sets
  - `-18`: Podcasts
- `--lra <valor>`: Loudness Range (padrão: 11)
- `--tp <valor>`: True Peak em dBTP (padrão: -1.5)
- `--output <pasta>`: Pasta de saída (padrão: `<pasta>/normalized`)
- `--dry-run`: Simular sem processar arquivos
- `--skip-if-close`: Pular arquivos já normalizados (diferença < 0.5 LUFS)
- `--one-pass`: Usar 1 pass (mais rápido, menos preciso)

#### Exemplos

1. **Normalizar para -14 LUFS (padrão Spotify):**
   ```bash
   dotnet run -- normalize-loudness "C:\Musicas"
   ```

2. **Simular normalização:**
   ```bash
   dotnet run -- normalize-loudness "C:\Musicas" --dry-run
   ```

3. **Normalizar para -13 LUFS (DJ sets):**
   ```bash
   dotnet run -- normalize-loudness "C:\Musicas" --lufs -13
   ```

4. **Especificar pasta de saída:**
   ```bash
   dotnet run -- normalize-loudness "C:\Musicas" --output "C:\Normalized"
   ```

5. **Modo rápido (1-pass):**
   ```bash
   dotnet run -- normalize-loudness "C:\Musicas" --one-pass
   ```

6. **Pular arquivos já normalizados:**
   ```bash
   dotnet run -- normalize-loudness "C:\Musicas" --skip-if-close
   ```

### Criar Executável

```bash
dotnet publish -c Release -o publish
publish\MusicTagger.exe "C:\Musicas\metadata.xlsx" "C:\Musicas" --download-artwork
publish\MusicTagger.exe normalize-loudness "C:\Musicas"
```

## Como Funciona

### Edição de Metadados

1. **Leitura da Planilha**: O script lê todos os metadados da planilha Excel
2. **Busca de Arquivos**: Procura por arquivos .m4a, .mp4 e .aac na pasta especificada (incluindo subpastas)
3. **Correspondência Inteligente**: Para cada arquivo de áudio, o script usa 3 estratégias de busca:
   - **Estratégia 1 - Match Exato**: Tenta correspondência exata normalizada
   - **Estratégia 2 - Núcleo do Título**: Remove informações extras (artista, remaster, parênteses) e compara o título principal
   - **Estratégia 3 - Similaridade**: Calcula similaridade entre palavras-chave (mínimo 50% de match)
4. **Atualização**: Se encontrar correspondência, atualiza todas as tags disponíveis (artista, álbum, gênero, ano)

### Normalização de Loudness

1. **Verificação do FFmpeg**: Valida se o FFmpeg está instalado e disponível
2. **Análise de Loudness** (1ª passagem): Mede o LUFS atual de cada arquivo
3. **Verificação de Skip**: Se `--skip-if-close` ativo, pula arquivos já normalizados
4. **Normalização** (2ª passagem, se não for `--one-pass`): Aplica filtros FFmpeg para atingir LUFS alvo
5. **Saída**: Salva arquivos normalizados na pasta de saída (padrão: `normalized/`)

#### O que é LUFS?

**LUFS** (Loudness Units relative to Full Scale) é um padrão internacional para medir o volume percebido pelo ouvido humano, ao contrário do peak/RMS que mede apenas amplitude.

**Por que normalizar?**
- Evita músicas muito altas ou baixas na playlist
- Volume consistente entre diferentes fontes
- Atende padrões de plataformas (Spotify, YouTube, etc.)

**Valores LUFS Recomendados:**
- **-14 LUFS**: Spotify, Apple Music, Amazon Music (streaming padrão)
- **-16 LUFS**: YouTube, podcasts
- **-13 LUFS**: DJ sets, clubes
- **-18 LUFS**: Podcasts falados

**Performance:**
- **2-pass (padrão)**: ~2-3x o tempo do arquivo (música de 3min = ~6-9min)
- **1-pass (`--one-pass`)**: ~1-1.5x o tempo do arquivo (menos preciso)

**Qualidade:**
- Bitrate de saída: 256 kbps
- Codec: AAC para M4A, MP3 para MP3 (mantém formato original)

### Correspondência Inteligente de Títulos

O script foi projetado para lidar com variações nos nomes de arquivos e títulos:

**Exemplos de correspondências que funcionam:**

| Nome do Arquivo | Título na Planilha | Match? |
|-----------------|-------------------|--------|
| `Queen - Bohemian Rhapsody (2011 Digital Remaster).m4a` | `Bohemian Rhapsody - Remastered 2011` | ✓ Sim |
| `01 - Imagine.m4a` | `Imagine` | ✓ Sim |
| `The Beatles - Hey Jude [Remastered].m4a` | `Hey Jude` | ✓ Sim |
| `Stairway to Heaven - Live at Madison Square.m4a` | `Stairway to Heaven` | ✓ Sim |

**O que é removido automaticamente:**
- Artista no início do nome (ex: "Queen - ")
- Informações entre parênteses: `(2011 Digital Remaster)`, `(Radio Edit)`
- Informações entre colchetes: `[Remastered]`, `[Live]`
- Palavras de versão: `Remastered`, `Remix`, `Live Version`, `Acoustic`, `Radio Edit`, etc.
- Anos em versões: `2011 Remaster`, `Remastered 2011`

### Normalização de Títulos

Para melhorar a correspondência, o script normaliza os títulos:
- Converte para minúsculas
- Remove acentos (á → a, é → e, etc.)
- Remove caracteres especiais
- Remove espaços extras

Isso significa que "Canção de Verão" corresponderá a "cancao de verao", "CANÇÃO DE VERÃO", etc.

## Formato de Saída

O script exibe informações detalhadas durante a execução:

```
=== Music Tagger ===

Lendo planilha: C:\Musicas\metadata.xlsx
Encontrados 150 registros na planilha

Encontrados 147 arquivos de áudio na pasta

[1] Match encontrado (núcleo do título): Queen - Bohemian Rhapsody (2011 Digital Remaster).m4a
  Arquivo buscado como: 'Queen - Bohemian Rhapsody (2011 Digital Remaster)'
  Título: Bohemian Rhapsody - Remastered 2011
  Artista: Queen
  Álbum: A Night at the Opera
  Gênero: Rock
  Ano: 1975
✓ Atualizado: Queen - Bohemian Rhapsody (2011 Digital Remaster).m4a

[2] Match encontrado (exato): imagine.m4a
  Arquivo buscado como: 'Imagine'
  Título: Imagine
  Artista: John Lennon
  Álbum: Imagine
  Gênero: Rock
  Ano: 1971
✓ Atualizado: imagine.m4a

[3] Match encontrado (similaridade): The Beatles - Hey Jude [Live].m4a
  Arquivo buscado como: 'The Beatles - Hey Jude [Live]'
  Título: Hey Jude
  Artista: The Beatles
  Álbum: 1
  Gênero: Rock
  Ano: 1968
✓ Atualizado: The Beatles - Hey Jude [Live].m4a

⊘ Sem match: unknown_song.m4a (buscado como: 'unknown song')

=== Resumo ===
Total de arquivos: 147
Matches encontrados: 145
Arquivos atualizados: 145
Erros: 0
Não encontrados: 2
```

## Modo Dry-Run

Use a opção `--dry-run` para ver quais mudanças serão feitas sem realmente modificar os arquivos:

```bash
dotnet run -- "metadata.xlsx" "C:\Musicas" --dry-run
```

Isso é útil para:
- Verificar se a planilha está formatada corretamente
- Ver quantos arquivos terão correspondência
- Confirmar os metadados antes de aplicá-los

## 🖼️ Download de Capas de Álbuns

O Music Tagger pode baixar automaticamente capas de álbuns da iTunes API.

### Como Funciona

1. Para cada música com correspondência encontrada, o script busca a capa do álbum na iTunes API
2. As capas são baixadas em alta qualidade (600x600 pixels)
3. Um sistema de cache evita downloads duplicados
4. A capa é embutida diretamente no arquivo de áudio

### Sistema de Rate Limiting

A iTunes API tem limites de requisições. O Music Tagger implementa um sistema inteligente de retry:

- **Detecta erros HTTP 429** (Too Many Requests) e **HTTP 403** (Forbidden)
- **Primeiro erro**: aguarda 10 segundos antes de tentar novamente
- **Erros seguintes**: aguarda 15 segundos entre tentativas
- **Máximo de 5 tentativas** por requisição
- **Rate limiting preventivo**: após 3+ erros consecutivos, aguarda 20s entre requisições

Isso garante que o download continue funcionando mesmo com limitações da API.

### Cache de Capas

As capas baixadas são armazenadas em `.album_cache/` para reutilização:

```
C:\Musicas\
├── .album_cache\
│   ├── Queen_-_A_Night_at_the_Opera.jpg
│   ├── John_Lennon_-_Imagine.jpg
│   └── ...
├── metadados ok\      (arquivos processados)
│   ├── song1.m4a
│   └── song2.m4a
└── ...
```

## 🔧 Solução de Problemas

### Arquivo não encontra correspondência

Se um arquivo não está sendo encontrado:
1. Verifique se o título na planilha corresponde ao título atual do arquivo ou ao nome do arquivo
2. Use o modo dry-run para ver como o título está sendo buscado
3. Certifique-se de que a coluna de título está nomeada corretamente no cabeçalho

### Erro ao ler planilha

- Verifique se a planilha está no formato .xlsx (não .xls)
- Certifique-se de que a primeira linha contém os cabeçalhos
- Feche a planilha no Excel antes de executar o script

### Erro ao processar arquivo de áudio

- Verifique se o arquivo não está corrompido
- Certifique-se de que é um arquivo válido (M4A/AAC/MP3/MP4)
- Verifique as permissões de arquivo

### Rate Limit da iTunes API

Se você ver muitas mensagens de rate limit:
- O script já lida com isso automaticamente, aguardando e tentando novamente
- Considere processar em lotes menores
- As capas em cache não precisam ser baixadas novamente

### FFmpeg não encontrado (Normalização)

Se ver erro "FFmpeg não encontrado":

**Windows (Recomendado - WinGet):**
```bash
winget install Gyan.FFmpeg
```

**Windows (Manual):**
1. Baixe FFmpeg em [https://www.gyan.dev/ffmpeg/builds/](https://www.gyan.dev/ffmpeg/builds/)
2. Extraia para `C:\ffmpeg`
3. Adicione `C:\ffmpeg\bin` ao PATH do sistema:
   - Pesquise "variáveis de ambiente" no Windows
   - Edite a variável PATH
   - Adicione `C:\ffmpeg\bin`
4. Reinicie o terminal

**macOS:**
```bash
brew install ffmpeg
```

**Linux:**
```bash
sudo apt install ffmpeg
```

**Verificar instalação:**
```bash
ffmpeg -version
```

**Nota:** O Music Tagger procura FFmpeg automaticamente nos seguintes locais:
- PATH do sistema
- `C:\Program Files\ffmpeg\bin\`
- `C:\ffmpeg\bin\`
- Pasta de instalação do WinGet

### Normalização muito lenta

- Use `--one-pass` para modo rápido (menos preciso)
- Use `--skip-if-close` para pular arquivos já normalizados
- Considere processar em lotes menores
- 2-pass é lento mas garante precisão máxima

### Arquivos normalizados com qualidade ruim

- O bitrate padrão é 256 kbps AAC (alta qualidade)
- Se seu arquivo original tem bitrate menor, não haverá perda
- Se precisa de qualidade superior, modifique `LoudnessNormalizer.cs:125` para aumentar o bitrate

## Licença

EPPlus é usado com licença NonCommercial. Para uso comercial, você precisará de uma licença comercial do EPPlus.

## 📁 Estrutura do Projeto

```
MusicTagger/
├── CLI/                          # Interface de linha de comando
│   ├── CommandLineParser.cs     # Parsing de argumentos
│   └── OutputFormatter.cs       # Formatação de saída no console
├── Utils/                        # Utilitários
│   └── TitleMatcher.cs          # Correspondência e normalização de títulos
├── AlbumArtDownloader.cs        # Download de capas de álbuns (iTunes API)
├── ExcelReader.cs               # Leitura de planilhas Excel
├── LoudnessNormalizer.cs        # Normalização de loudness (FFmpeg)
├── MusicMetadata.cs             # Modelo de dados de metadados
└── Program.cs                   # Ponto de entrada da aplicação
```

### Componentes Principais

#### CLI (Interface de Linha de Comando)
- **CommandLineParser**: Responsável por parsear argumentos e opções da linha de comando
- **OutputFormatter**: Centraliza toda formatação e saída no console, incluindo progress bars, ETAs e resumos

#### Utils (Utilitários)
- **TitleMatcher**: Implementa estratégias de correspondência de títulos
  - Normalização de strings (remoção de acentos, caracteres especiais)
  - Extração do título principal (remoção de versões, remasters, etc.)
  - Algoritmo de similaridade (Jaccard similarity)
  - 4 estratégias de matching: exato, núcleo do título, similaridade

#### Serviços
- **AlbumArtDownloader**: Gerencia download de capas com cache e rate limiting
- **LoudnessNormalizer**: Integração com FFmpeg para normalização LUFS
- **ExcelReader**: Lê planilhas Excel e mapeia colunas dinamicamente

## Pacotes Utilizados

- **EPPlus** (7.0.5): Leitura de planilhas Excel
- **TagLibSharp** (2.3.0): Manipulação de tags de áudio
