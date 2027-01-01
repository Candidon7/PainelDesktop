<p align="center"><img src="PainelDesktop.png" width="96" alt="Painel Desktop"></p>

# Painel Desktop

[YouTube · @CandidoN7](https://www.youtube.com/@CandidoN7) · [X · @candido_n7](https://x.com/candido_n7)

Painéis personalizáveis para Windows 11. Acompanhe CPU, GPU, memória, disco e rede, controle a música e escolha a saída de som sem substituir a barra de tarefas.

**[Guia visual em PDF](docs/Guia-Painel-Desktop.pdf)** — Conheça os blocos, os controles e as unidades de medida. Inclui o Clima (opcional e desligado por padrão).

**[Baixar para Windows x64](https://github.com/Candidon7/PainelDesktop/releases/latest/download/PainelDesktop-Windows-x64.zip)** · [Manual](MANUAL.md) · [Versões](https://github.com/Candidon7/PainelDesktop/releases)

![Barra de jogos, CPU, GPU, RAM e rede com dados de exemplo](imagens/barra.png)

## Requisitos

| Para usar | O que instalar ou configurar |
| --- | --- |
| Painel básico | Windows 11 x64 e [.NET Desktop Runtime 10 x64](https://dotnet.microsoft.com/pt-br/download/dotnet/10.0). Escolha **Desktop Runtime**. |
| Temperaturas | [HWiNFO64](https://www.hwinfo.com/download/) com sensores ativos e **Shared Memory Support** habilitado. A disponibilidade varia conforme o hardware. |
| Baterias de mouse, headset e controles | **[BatteryHub](https://github.com/krisgfx9/Wireless-Device-Battery-Monitor)** em execução, em versão compatível que atualize o arquivo WirelessBattery descrito no [manual](MANUAL.md). |
| Música e vídeo | Spotify ou Deezer para Windows, ou um vídeo no navegador, com sessão de mídia ativa. Comandos alternativos dependem de spotify_cli.exe. |
| Limite do Codex | Sessões locais compatíveis. Esse indicador começa desligado. |

Quando o HWiNFO não fornece dados da GPU, o painel pode mostrar a atividade pelo contador do Windows. HWiNFO e BatteryHub são opcionais e instalados separadamente. Oculte os blocos que não usa em **Personalizar painéis → Painéis**.

## Primeiros passos

1. Baixe o ZIP para Windows e extraia **todos** os arquivos em uma pasta com permissão de escrita.
2. Execute **PainelDesktop.exe**. Dê dois cliques no ícone da bandeja para personalizar.
3. Escolha um tema, ajuste sombra e transparência e organize os blocos. Use **Salvar e fechar**.

## Biblioteca de jogos vazia por padrão

A versão pública não inclui jogos, ROMs, emuladores, atalhos pessoais. Abra **Personalizar painéis → Atalhos → Adicionar…**, selecione seus próprios atalhos e salve. No menu Jogos, digite para buscar e use o botão direito para favoritar.

## Novidades da 1.3 (beta)

- **13 temas em relevo**, opcionais, na barra, nos menus e no Volume. O visual anterior continua disponível.
- **Volume novo:** botão giratório, desenho do som, **volume de cada aplicativo** e abas **Saída** e **Microfone**, com mudo em um clique.
- **Música e vídeo no mesmo card:** Spotify, Deezer e o vídeo do navegador.
- **Ícones de CPU, GPU e Jogos**, com brilho que liga e desliga, e novo ícone de memória.
- **Quem está usando a memória:** pare o mouse no bloco para ver os 5 maiores.
- **Alerta de temperatura** de CPU e GPU e **proteção para telas OLED**, ambos opcionais.
- **Menu Jogos** abre na hora e mostra uma silhueta ao arrastar um jogo.
- Correção da barra no segundo monitor.
## Novidades da 1.2

- **Clima** da sua cidade, opcional: escolha em **Geral** e ligue em **Painéis**.
- **Escolha do monitor** em que a barra aparece, em **Posição**.
- **Alt+B** traz a barra para a frente por alguns segundos.
- **Visível no Win+D**, opcional, em **Geral**.
- **Spotify:** a roda do mouse no card muda só o volume do Spotify; sobre a capa ou a barra de tempo, avança e volta a música.
- **Luz na cor da capa**, letreiro para nomes grandes e menus com animação de mola.
- O botão de coração, de Músicas curtidas, saiu nesta versão.

## Dicas

- Passe o mouse sobre CPU ou GPU para consultar até 40 leituras recentes.
- Use Ctrl+K para localizar uma configuração e Ctrl+F para buscar jogos.
- Passe o mouse sobre o card **Som** e gire a roda, sem clicar. Cada passo aumenta ou diminui o volume em dois pontos percentuais.

## Personalização

![Seleção de temas e transparência em uma instalação com zero atalhos](imagens/temas.png)

## Compilar

Com o SDK .NET 10 instalado no Windows, execute na raiz do projeto:

    dotnet build PainelDesktop.csproj -c Release

O aplicativo usa C# e Windows Forms. Os arquivos compilados ficam em bin/Release. Preserve a privacidade dos seus dados evitando compartilhar preferências, diagnósticos e histórico local.

## Ajuda e feedback

No aplicativo, abra **Personalizar painéis → Suporte** para consultar atualizações e copiar um diagnóstico técnico que você pode revisar antes de compartilhar.

- [Relatar um erro](https://github.com/Candidon7/PainelDesktop/issues/new?template=erro.yml)
- [Sugerir uma funcionalidade](https://github.com/Candidon7/PainelDesktop/issues/new?template=recurso.yml)
- [Sugerir uma melhoria visual](https://github.com/Candidon7/PainelDesktop/issues/new?template=visual.yml)
- [Pedir ajuda](https://github.com/Candidon7/PainelDesktop/issues/new?template=ajuda.yml)

Consulte os [relatos existentes](https://github.com/Candidon7/PainelDesktop/issues) antes de abrir um novo. As conversas são públicas. Revise capturas de tela e remova dados pessoais.

## Licença

Código sob a [licença MIT](LICENSE). A lista de municípios tem [licença própria](Municipios-LICENSE.txt). Dados de clima de [Open-Meteo](https://open-meteo.com/).
