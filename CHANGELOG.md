# Registro de Mudancas - ThermoSync

## Versao 1.6.8

### Discos: S.M.A.R.T. completo
- Leitura direta do log de saude NVMe e dos atributos S.M.A.R.T. de SSDs e HDs SATA.
- Novas informacoes em cada disco: tempo ligado, vezes que foi ligado, desligamentos inesperados, total gravado e lido (em GB/TB), comandos de leitura/escrita, tempo ocupado do controlador, area reserva, erros de integridade, setores realocados, pendentes e incorrigiveis, erros de cabo (CRC), tempo acima da temperatura de alerta e critica, todos os sensores de temperatura, rotacao, tamanho de setor, tabela de particoes, data de fabricacao e espaco livre de cada unidade.
- Novos avisos no selo de saude: alerta critico do NVMe, area reserva abaixo do limite, setores pendentes/incorrigiveis, setores realocados e erros de CRC (cabo SATA).
- Dados organizados em 3 colunas; o relatorio exportado inclui tudo.

### SYNC BENCH > Disco: setores defeituosos
- Novo teste somente leitura (modo rapido de 10% ou completo, com cancelamento) que aponta setores ilegiveis e leituras lentas.

### Melhorias gerais
- Clock da CPU na Visao Geral, overlay e SYNC BENCH agora e a media dos nucleos ativos (carga a partir de 10%), como no Gerenciador de Tarefas.
- Sistema: data de instalacao do Windows e bloco "Computador / notebook" com fabricante, modelo, familia e SKU.
- Janela maximizada nao fica mais atras da barra de tarefas, em qualquer lado da tela.
- Stress test: registro redimensionavel (arraste a divisoria) e linha com CPU, GPU e RAM da maquina.

## Versao 1.6.7

### Reparo Automatico do WinGet Apos Formatar (SYNC TOOLS / SYNC MAKER)
- Corrigida a falha em que todas as instalacoes via winget terminavam com `0x8A15004B` ("Failed when opening source(s); try the 'source reset' command") em um Windows recem-formatado.
- Antes da primeira instalacao da sessao, o `AppInstaller.cs` verifica se a fonte `winget` abre. Se nao abrir, repara em cascata: `winget source reset --force` + `winget source update`; reinstalacao do catalogo (`source.msix`/`source2.msix`) direto da CDN da Microsoft; e, por ultimo, atualizacao do Instalador de Aplicativo (`aka.ms/getwinget`).
- Se o winget nao existir no PC, o ThermoSync tenta registrar o Instalador de Aplicativo nativo (`Add-AppxPackage -RegisterByFamilyName`) e, se preciso, baixa a versao mais recente. O botao INSTALAR SELECIONADOS deixa de ficar bloqueado sem winget.
- As instalacoes agora usam `--source winget` (evita depender da fonte `msstore`) e, se ainda acusarem erro de fonte, o reparo e forcado e o app e reinstalado automaticamente uma vez.
- O status de cada app mostra a etapa do reparo em andamento; comandos auxiliares tem tempo limite para nunca travar a tela.

## Versao 1.6.6

### Filtragem Estrita do Alerta de Ventoinha Parada para CPU Fan (SYNC FAN / SETTINGS)
- Corrigida a deteccao de falha mecanica/parada para focar exclusivamente na ventoinha do processador (`CPU Fan`). O algoritmo agora ignora ventoinhas de chassi, gabinete e conectores auxiliares da placa-mae (`Sys Fan`, `Chassis Fan`, etc.), eliminando falsos positivos na bandeja.
- Ajustado o watchdog do `FanControlService.cs`: conectores virtuais ou headers sem tacometro de medicao de rotacao (`RPM is null`) nao sao mais marcados como travados. O alerta agora exige que o sensor exista e reporte comprovadamente `0 RPM` com comando PWM ativo.

## Versao 1.6.5

### Perfis Extremo e Zero Fan no SYNC FAN
- Adicionados os chips de selecao `Extremo (100%)` e `Zero Fan (0 RPM)` diretamente na interface da pagina principal de ventoinhas (SYNC FAN).
- Implementado o modo `ZeroFan` no `FanControlService.cs`, mantendo as ventoinhas totalmente desligadas (0% PWM / 0 RPM) em temperaturas de repouso abaixo de 50 C, acionando rampa progressiva e segura a partir de 50 C.
- Expandida a faixa de ajuste dos controles manuais e de curva termica: os sliders de velocidade manual e pontos de repouso (P1 e P2) agora descem ate 0% de PWM, permitindo configuracao personalizada de Zero Fan sem bloqueio de valor minimo anterior (15%).

### Central de Notificacoes e Limiares de Alerta nas Configuracoes (SYNC SETTINGS)
- Criado um novo cartao dedicado "ALERTAS & NOTIFICACOES DE HARDWARE" na tela de Configuracoes.
- Adicionada opcao para ativar ou desativar individualmente o alerta de ventoinha da CPU parada (0 RPM / possivel defeito).
- Disponibilizados campos diretos e acessiveis para definir os limiares de alerta de temperatura de CPU, GPU, Hotspot, uso de RAM e intervalo entre disparos (cooldown), sem necessidade de navegar para abas de integracao remota.
- Sincronizacao bidirecional instantanea dos limites com persistencia automatica no arquivo de configuracoes.

## Versao 1.6.4

### Sistema de Alertas Locais Independente de Webhooks (SYNC SETTINGS)
- Desacoplamento completo do sistema de notificacoes locais (tray balloon) dos webhooks de alerta (Gotify, Discord, Telegram). Alertas de temperatura, RAM e ventoinha travada agora disparam notificacoes do Windows sem exigir configuracao de nenhum webhook remoto.
- Adicionadas duas novas configuracoes em `AppSettings.cs`: `AlertLocalEnabled` (padrao ativado) para habilitar/desabilitar notificacoes locais e `AlertFanStallEnabled` (padrao ativado) para controlar o alerta de ventoinha travada.

### Alerta de Ventoinha Travada via Notificacao do Windows (SYNC FAN)
- Implementada a subscricao do evento `OnFanStalled` do `FanControlService` diretamente no loop de telemetria principal, garantindo deteccao de stall em todos os ciclos de monitoramento (nao apenas quando a aba de ventoinhas esta visivel).
- Quando uma ventoinha esta com comando PWM acima de 35% e RPM zerado por 5 ciclos consecutivos, uma notificacao tray balloon e exibida com o nome da ventoinha afetada e o percentual de PWM comandado.

### Registro Duplo de Inicializacao com o Windows (SYNC SETTINGS)
- Reimplementado `SetStartWithWindows()` para registrar simultaneamente a chave `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` com entrada `StartupApproved\Run` (valor binario 0x02 = habilitado) e a tarefa agendada via Task Scheduler com `RunLevel: HighestAvailable`.
- A chave de registro garante exibicao na aba "Aplicativos de Inicializacao" do Gerenciador de Tarefas, enquanto o Task Scheduler garante a execucao elevada sem bloqueio do UAC.
- `IsStartWithWindowsEnabled()` agora verifica a chave Run primeiro (mais confiavel para visibilidade no Task Manager), com fallback para o Task Scheduler.

### Fechar para a Bandeja Desativado por Padrao (SYNC SETTINGS)
- Alterado o valor padrao de `CloseToTray` de `true` para `false` em `AppSettings.cs`. Novos usuarios iniciam com o comportamento padrao de fechar o programa ao clicar no X, sem precisar desmarcar manualmente a opcao.

## Versao 1.6.3

### Perfil Extremo para Ventoinhas a 100% (SYNC FAN / SYNC GAMES)
- Implementado o tratamento do perfil `Extreme` em `FanControlService.cs`. O perfil forca imediatamente 100% de modulacao PWM em todas as ventoinhas controlaveis da placa-mae e placa de video.
- Integrado ao seletor de perfil termico de jogos (`LFanPanel`) no SYNC GAMES, garantindo refrigeracao maxima continua durante partidas competitivas.

### Restauracao da Exibicao no Gerenciador de Tarefas (Inicializacao com o Windows)
- Implementado registro duplo de inicializacao em `MainWindow.Settings.cs`:
  1. Chave de registro `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` e declaracao em `StartupApproved\Run`: exibe confiavelmente o ThermoSync na aba "Aplicativos de Inicializacao" do Gerenciador de Tarefas do Windows, com status Habilitado.
  2. Tarefa agendada via Task Scheduler (`schtasks.exe` com `RunLevel: HighestAvailable`): garante a inicializacao real com privilegios elevados de administrador no logon, sem bloqueio silencioso do UAC.
- Remocao sincronizada de ambos os registros ao desmarcar a opcao de inicializacao.


## Versao 1.6.2

### Controle Automatico de Ventoinhas por Jogo (SYNC FAN / SYNC GAMES)
- Corrigida a sobreposicao ciclica de perfil no temporizador principal de 1 segundo: o modo padrao global (`FanMode`) nao sobrescreve mais a curva configurada no perfil do jogo durante a sessao ativa.
- Implementada deteccao automatica em segundo plano de processos em primeiro plano via `FrameMonitor`: jogos configurados que forem iniciados fora do launcher interno (diretamente pela Steam, Epic Games, Riot ou atalhos) agora ativam dinamicamente a curva termica especificada no perfil e restauram o modo padrao ao encerrar.
- A curva termica do jogo (Silencioso, Equilibrado, Desempenho ou Personalizado) agora calcula e atualiza a modulacao PWM em tempo real segundo a temperatura de CPU e GPU ao longo de toda a gameplay.

### Otimizacao do Historico de Telemetria CSV (SYNC SETTINGS)
- Removidas as colunas `DiskTemp` e `DiskLoad` do fluxo de gravacao continua de telemetria diária (`TelemetryLogger.cs`), reduzindo o footprint de I/O em disco e simplificando a analise no Excel.
- Atualizado o analisador estatistico (`TelemetryAnalyzer.cs`) para suporte transparente tanto ao novo schema de 17 colunas quanto aos arquivos legados de 19 colunas.

### Ajuste de Interface na Aba de Rede (SYNC NET)
- Corrigida a altura e o alinhamento vertical dos campos de texto de Host/IP e Porta (`TxtHomelabNetHost` e `TxtHomelabNetPort`), evitando que os caracteres numericos sejam cortados inferiormente por restricoes de layout do template.

### Publicacao de Releases Singulares no GitHub Actions
- Atualizado o workflow `.github/workflows/publicar.yml` para extrair exclusivamente a secao da versao publicada a partir do `CHANGELOG.md`, eliminando a repeticao de todo o historico do projeto nas notas individuais de cada release.


## Versao 1.6.1

### Graficos Nativos PGFPlots em Relatorios LaTeX (SYNC DISKS / REPORT)
- Integrada geracao de graficos vetoriais de alta qualidade com o pacote `pgfplots` (compatibilidade 1.18) e notacao de unidades `siunitx` diretamente no exportador `.tex` de `ReportBuilder.cs`.
- Renderizacao automatica de grafico de barras para o perfil termico dos sensores principais (CPU, GPU e demais componentes criticos).
- Renderizacao de grafico comparativo para historico de testes de benchmark registrados.

### Controle Remoto de Energia via Webhooks REST (Homelab / Home Assistant)
- Adicionados endpoints HTTP assincronos em `HomelabService.cs`:
  - `POST /api/power/sleep`: Suspensao do sistema (S3 Sleep) via P/Invoke `Powrprof.dll SetSuspendState`.
  - `POST /api/power/lock`: Bloqueio imediato da estacao de trabalho via `user32.dll LockWorkStation`.
  - `POST /api/power/reboot`: Reinicializacao controlada do Windows via `shutdown.exe /r /t 5`.
  - `POST /api/power/shutdown`: Desligamento seguro do sistema via `shutdown.exe /s /t 5`.
  - `POST /api/power/cancel`: Aborto de reinicializacao ou desligamento pendente via `shutdown.exe /a`.
- Temporizacao segura de 600 ms para descarregar a resposta JSON ao cliente HTTP antes do acionamento do estado de energia.

### Painel Web Homelab v1.6.1 (/dash)
- Cartao interativo de Controle de Energia com botoes para Suspender, Bloquear, Reiniciar e Desligar, com caixas de dialogo de confirmacao e notificacoes de status.
- Monitoramento da latencia DPC do kernel Windows diretamente no cabecalho do cartao com alertas visuais por limiar de jitter.
- Metrica Prometheus `thermosync_dpc_latency_microseconds` exportada em `/metrics`.


## Versao 1.6.0

### Dashboard Web Embutido (/dash e /)
- Servidor web interno em `HomelabService.cs` agora serve uma Single Page Application (SPA) responsiva completa em `/dash` e `/`, sem dependencias externas de CDN ou internet.
- Conexao em tempo real via Server-Sent Events (`/api/stream`) exibindo telemetria ao vivo de CPU, GPU, Hotspot, RAM, discos, throttling e jogo ativo.
- Graficos sparkline em tempo real renderizados em Canvas nativo com JavaScript puro.
- Acesso rapido com botao dedicado na aba de Integracao e atalho direto no menu de contexto da bandeja do sistema (System Tray).

### Diagnostico de Latencia DPC e Drivers do Kernel (SYNC OPTIMIZE)
- Criado `Hardware/LatencyWatchdog.cs` para medicao de alta precisao de jitter de despachador do Windows via `QueryPerformanceCounter` sob timers multimídia de 1 ms e agendamento de prioridade critica de thread (`TimeCritical`).
- Avaliacao de picos de latencia de interrupcoes causados por drivers de placa de video, audio ou rede que provocam micro-stuttering e engasgos em jogos competitivos.
- Cartao dedicado em `PageOptimize` com classificacao automatica (Excelente, Bom, Atencao ou Critico) e recomendacoes de sistema.

### Relatorios Tecnicos em Codigo LaTeX (SYNC DISKS / REPORT)
- Preambulo de exportacao `.tex` em `ReportBuilder.cs` enriquecido com os pacotes `siunitx` e `pgfplots` (compatibilidade 1.18) para documentacao academica e bancada de engenharia.

## Versao 1.5.8

### Aprimoramento do Botao de Atualizacao no Cabecalho
- Corrigido o direcionamento do clique para a aba de Configuracoes (`PageSettings`), ativando visualmente o RadioButton `NavSettings` e expandindo a categoria no menu lateral.
- Integrado o disparo automatico de download e instalacao imediata ao clicar no icone superior.
- Implementada animacao de rotacao continua (spinner de carregamento via `RotateTransform`) e atualizacao do tooltip com a porcentagem de progresso em tempo real durante a transferencia.

### Formatacao do Historico de Telemetria CSV (Compatibilidade Excel)
- Adicionada declaracao explicita de separador `sep=;` e codificacao UTF-8 com BOM (`UTF8Encoding(true)`) na gravacao dos logs diarios em `TelemetryLogger.cs`.
- Substituido delimitador interno por ponto e virgula (`;`), eliminando a aglutinacao de dados em uma unica celula ao abrir no Excel em sistemas pt-BR.
- Atualizado `TelemetryAnalyzer.cs` para detectar dinamicamente delimitadores `;` e `,`, mantendo compatibilidade total com historicos legados.

### Cena de Jogo e Estresse Grafico Intensificado (SYNC BENCH)
- Aumentada densidade de vegetacao e objetos instanciados para 70.000 arvores e malha de terreno para 640x640 vertices (409 mil vertices), tornando o vale muito mais denso e visualmente preenchido.
- Implementada iluminacao especular Blinn-Phong com Fresnel Schlick e sub-surface scattering por fragmento no pixel shader de terreno e folhagens.
- Simulacao de agua atualizada com 10 ondas trocoidais simultaneas e dispersao especular dupla.
- Adicionado estagio de pos-processamento com raios crepusculares volumetricos (God Rays) executando 16 amostras radiais em espaco de tela por pixel. Isso escala diretamente com a resolucao da tela (33 milhoes de taps em 1080p contra 132 milhoes de taps em 4K), fazendo a carga de 4K penalizar a GPU de forma realista como em jogos AAA modernos.

## Versao 1.5.7

### Inicializacao com o Windows via Task Scheduler
- Substituicao do registro de inicializacao padrao (`HKCU\Run`) pela criacao de tarefas agendadas elevadas via `schtasks.exe` com XML schema v1.2 (`RunLevel: HighestAvailable`).
- Resolvido o bloqueio silencioso do UAC durante o logon do Windows, garantindo que o aplicativo inicie normalmente mesmo exigindo manifesto de administrador.

### Notificacao de Atualizacao no Cabecalho
- Adicionado icone indicador de nova versao no canto superior direito da janela principal, ao lado do seletor de tema.
- Verificacao silenciosa em segundo plano durante a inicializacao; ao detectar release mais recente no GitHub, o botao fica visivel com tooltip detalhando versao e tamanho do executavel.
- Navegacao direta para a tela de instalacao ao clicar no icone.

### Resiliencia do Overlay (OSD) e Ativacao Automatica
- Integrado hook de eventos do sistema `EVENT_OBJECT_LOCATIONCHANGE` em `OverlayWindow.xaml.cs`, garantindo reposicionamento e elevacao imediata de z-order (`HWND_TOPMOST`) contra sobreposicoes de janelas de jogos em modo sem borda.
- Adicionada opcao de perfil `AutoOverlay` no SYNC GAMES para ativar o overlay de telemetria automaticamente ao iniciar o jogo e restaurar o estado anterior ao encerrar.

### Gerenciador de Afinidade de Processador (SYNC GAMES)
- Criado `CpuAffinityManager.cs` utilizando `GetLogicalProcessorInformationEx` para deteccao de topologia de nucleos hibridos (P-Cores vs E-Cores) e processadores AMD dual-CCD com 3D V-Cache.
- Suporte a perfis de afinidade por jogo: Todos os nucleos, Apenas P-Cores, CCD com V-Cache e Sem SMT (apenas nucleos fisicos).

### Diagnostico de Nucleos em Falhas WHEA (SYNC OC)
- Implementada extracao de `ProcessorAPICID` a partir do XML de eventos do log do Windows (`Microsoft-Windows-WHEA-Logger` IDs 18 e 19).
- Mapeamento do identificador APIC para indice do nucleo de processamento, indicando quais cores apresentaram instabilidade no teste de estresse.

### Watchdog de Ventoinhas Travadas (SYNC FAN)
- Implementado monitoramento de travamento em `FanControlService.cs`: gera notificacao e evento de alerta quando a rotacao (RPM) permanece zerada sob comando de PWM igual ou superior a 35% por 5 ciclos consecutivos.

### Endpoint Server-Sent Events (/api/stream)
- Implementado endpoint HTTP `/api/stream` em `HomelabService.cs` com transmissao continua (`text/event-stream`), fornecendo snapshots de telemetria em formato JSON a cada 1 segundo para integracoes e automacoes de homelab.

### Projecao de Longevidade de SSD (SYNC DISKS)
- Calculo de taxa de gravacao media diaria (GB/dia) e projecao de vida util restante em anos com base no historico de gravacoes e desgaste S.M.A.R.T.

### Relatorio de Sessao Pos-Jogo
- Contabilizacao automatica da duracao da sessao e exibicao de resumo visual no encerramento da execucao do jogo.

## Versao 1.5.6

### Diagnostico e Correcao da Telemetria CSV
- Centralizado caminho de armazenamento de telemetria em `TelemetryLogger.LogDir`, unificando a gravacao em `%AppData%\ThermoSync\telemetry` e a abertura da pasta pela interface.
- Adicionadas colunas eletricas (`CpuPowerW`, `GpuPowerW`) e diagnostico de corte (`ThrottlingStatus`) ao schema CSV dos logs diarios rotativos.
- Adicionado indicador de arquivo ativo e contagem de amostras gravadas em tempo real na aba de Configuracoes.

### Controle Termico com Histerese e Suavizacao Acustica (SYNC FAN)
- Implementada histerese termica configuravel (padrao: 3 C) e rampa de amortecimento de desaceleracao (ramp-down) em `FanControlService.cs`, eliminando oscilacoes bruscas de rotacao (fan revving).
- Aceleracao imediata sob aumento de temperatura preservando protecao de hardware.
- Integracao do ajuste de histerese na interface grafica e avaliacao continua de perfil ativo no loop principal.

### Eficiencia Energetica (Pontos por Watt) e Comparador de Benchmarks (SYNC BENCH)
- Calculo integrado de consumo eletrico medio (Watts) durante benchmarks de CPU (Render e Simulacao) e GPU.
- Exibicao da metrica de eficiencia energetica `pts/W` para avaliacao precisa de undervolt e overclock.
- Indicador comparativo com o teste imediatamente anterior do historico exibindo delta percentual de pontuacao, delta de temperatura e delta de frequencia.

### Watchdog de TDR para Estresse de GPU e VRAM (SYNC OC)
- Monitoramento de integridade e recuperacao de driver via DirectX TDR (`DeviceRemovedReason`) em `GpuVramBench` e `GpuBurn`.
- Registro do status de integridade do driver de video no relatorio de estabilidade.

### Homelab: Metricas S.M.A.R.T. no Prometheus e Dashboard Grafana
- Exportacao de metricas de armazenamento no Prometheus: `thermosync_disk_temperature_celsius`, `thermosync_disk_health_percentage` e `thermosync_disk_load_percent`.
- Adicionado arquivo de provisionamento `homelab/grafana_dashboard.json` com gauges termicos, metricas de potencia integrada, clocks e status de throttling.

### Alternancia Automatica de Plano de Energia para Jogos (SYNC GAMES)
- Criado `PowerPlanManager.cs` com chamadas nativas Win32 PowrProf (`PowerSetActiveScheme` e `PowerGetActiveScheme`), eliminando spawning de processos externos.
- Alternancia automatica para Alto Desempenho ao iniciar jogos pelo launcher ou ao detectar jogos em primeiro plano pelo `FrameMonitor`, restaurando o plano anterior ao encerrar.

## Versao 1.5.5

- Corrigido comportamento de inicializacao: a janela nao minimiza mais sozinha apos o carregamento dos sensores.
- A inicializacao minimizada na bandeja agora so ocorre quando acionada com o parametro `--minimized` (ex.: no boot com o Windows), iniciando diretamente oculta sem piscar na tela.
- Abertura interativa manual (duplo clique / atalho) mantem a janela aberta continuamente.

## Versao 1.5.4

- Corrigido layout do painel de benchmark Render (CPU) em monitores ultrawide: a area de render agora tem largura maxima limitada e o painel lateral mantem scroll correto sem cortar conteudo.

## Versao 1.5.3

- Bump de versao para release de atualizacao automatica.
- Inclui todas as funcionalidades da v1.5.2 (throttling, REST API, curvas de ventoinha, VRAM stress, perfis de disco, export Markdown).

## Versao 1.5.2

### Deteccao e Registro de Throttling (Thermal e Power Limit)
- Implementada deteccao ativa de estrangulamento termico (TjMax, Thermal Slowdown) e limitadores eletricos (Power Limit / Power Brake) via `Hardware/ThrottlingDetector.cs`.
- Adicionados badges de status nos dashboards, nas abas de benchmark (Render, GPU, Simulacao) e no painel de Teste de Estresse (completando a grade 3x3 de monitoramento).
- O teste de estabilidade (SYNC OC) agora audita continuamente se houve corte termico ou limitador de energia ativo durante o teste e grava o resultado no historico e no relatorio.

### API Homelab Ampliada (JSON, Health e CORS)
- Implementados novos endpoints HTTP internos em `Services/HomelabService.cs`:
  - `GET /api/telemetry`: retorna snapshot consolidado em JSON contendo temperaturas, clocks, potencias, dados de throttling, uso de memoria e FPS de jogos ativos.
  - `GET /api/health`: endpoint para checagem de integridade e uptime da aplicacao.
- Adicionado suporte completo a CORS (`Access-Control-Allow-Origin: *`, metodos GET e OPTIONS) para consumo direto da telemetria a partir de dashboards web, Home Assistant e containers.

### Perfis Sinteticos de Armazenamento (DiskBench)
- Adicionado seletor de perfil de teste no SYNC BENCH (Disco):
  - **Completo:** Leitura e escrita sequenciais (1 MB) + acessos aleatorios 4K (Q1 e Q8).
  - **Apenas Sequencial:** Teste de taxa de transferencia bruta (MB/s).
  - **Apenas 4K & Latencia:** Foco em IOPS e latencia media em microssegundos (us) para diagnostico de tempo de resposta em SSDs NVMe e SATA.

### Curva Customizada de Ventoinhas (SYNC FAN)
- Novo perfil de controle de ventiladores "Curva Customizada", mantendo intacto o modo "Manual (Fixo)".
- Permite calibrar a resposta PWM em 4 estagios termicos (35 C, 55 C, 70 C e 85 C) com interpolacao linear continua.
- Selecao do sensor de referencia termico para a curva: temperatura da CPU, da GPU ou a maior entre ambas (`max(CPU, GPU)`).

### Relatorios em Markdown e HTML Aprimorado
- Adicionado suporte nativo a exportacao de relatorios em formato Markdown (`.md`) para documentacao em repositorios e bancadas de teste.
- Atualizacao visual dos relatorios gerados com tabelas estruturadas, omitindo numeros de serie e incluindo diagnosticos de throttling e estabilidade.

### Teste de Estresse de VRAM Dedicado (Direct3D 11)
- Implementada classe de teste de memoria de video `Benchmarks/GpuVramBench.cs` baseada em buffers Direct3D 11 em espaco de memoria GDDR.
- Gravacao e validacao continua de padroes de tensao e alternancia de bits (0x55555555, 0xAAAAAAAA, walking bits e ruido pseudo-aleatorio) com contagem de erros de integridade.
- Integrado como opcao de alvo de verificacao ("VRAM (GPU)") no SYNC OC.

### Instalador do Driver PawnIO com Auto-Recuperacao
- Corrigida a falha de instalacao em sistemas Windows onde as fontes do WinGet estao corrompidas ("Falha ao abrir a origem(s); tente o comando 'source reset' se o problema persistir").
- Implementada estrategia de auto-recuperacao em tres camadas no instalador do PawnIO:
  1. Tentativa padrao de instalacao via WinGet.
  2. Execucao automatica de `winget source reset --force` e atualizacao de fontes caso a primeira tentativa falhe, com nova tentativa de instalacao.
  3. Fallback automatico para download direto do binario oficial `PawnIO_setup.exe` a partir das releases do GitHub para a pasta temporaria (`%TEMP%`) e execucao assistida.
- Adicionada rotina de download direto do GitHub quando o utilitario WinGet nao estiver disponivel no sistema operacional.

## Versao 1.5.1

### Visao Geral com Multiplos Discos
- Corrigida a tabela de componentes da Visao Geral que exibia apenas a particao C. O ThermoSync agora lista todas as unidades e discos instalados no sistema (C:, D:, etc.) com capacidade, espaco livre e status.

### Telemetria em Tempo Real nos Benchmarks ("Durante o Teste")
- Implementado monitoramento de hardware sob estresse em tempo real em todas as abas do SYNC BENCH:
  - **Render (CPU):** temperatura, clock medio de todos os nucleos, consumo (W), carga da CPU e contagem de threads.
  - **Cena de Jogo (GPU) e Ray Tracing (GPU):** temperatura do nucleo, hotspot, clock da GPU, carga da GPU, consumo (W) e uso de VRAM (usado/total).
  - **Simulacao de Jogo (CPU):** temperatura, clock medio, consumo e carga dos nucleos em tempo real durante a fisica e IA das unidades.
  - **Memoria e Carregamento (RAM):** memoria instalada, em uso, livre, percentual de ocupacao e temperatura/carga da CPU.
  - **Disco:** unidade selecionada, modelo fisico do dispositivo, temperatura do sensor de armazenamento, espaco livre e carga de atividade do disco.
- Removido o bloqueio que pausava as leituras de sensores durante os benchmarks, permitindo telemetria contínua e sem congelamentos.

### Reformulacao Grafica da Cena de Jogo (GPU)
- Corrigida a cena desbotada: ajustada dispersao atmosferica com reducao da neblina cinza opaca e transicao de ceu azul realista.
- Leito do rio esculpido no relevo para fluxo de agua continuo por todo o vale (WaterY = 7.5f).
- Shader de agua aprimorado com reflexos especulares do sol, calculo de Fresnel e tonalidade alpina translucida.
- Albedos de grama, rocha e neve reequilibrados com iluminacao solar de alto contraste e sombras difusas.

### Script de Publicacao (publicar.bat)
- Adicionada solicitacao automatica de elevacao administrativa (UAC). Evita falha de acesso negado no fechamento de instancias ativas do ThermoSync antes do build.

### Historico de Benchmarks Melhorado
- Novo template `BenchHistory` para todas as secoes de historico: data completa (dd/MM/yyyy HH:mm), nota destacada, barra proporcional e detalhes expandidos.

## Versao 1.4.0

### Instalador de Apps e Utilitarios Pos-Formatacao
- Suporte a instalacao direta via releases oficiais do GitHub: integrado para ferramentas sem pacote atualizado no winget (`storytold/pdfcraft` e `storytold/wordcraft`). O ThermoSync consulta a API do GitHub, faz o download do binario instalador `.msi` e executa a instalacao silenciosa via `msiexec`.
- Catalogo expandido com 15 softwares essenciais organizados por categorias:
  - **Runtimes Essenciais:** Microsoft Visual C++ 2015-2022 Redistributable (x64 e x86), DirectX End-User Runtimes, .NET Desktop Runtime 8.0.
  - **Produtividade & Documentos:** PdfCraft (manipulador de PDFs com OCR e split/merge) e WordCraft (editor e conversor de documentos).
  - **Navegadores:** Google Chrome e Mozilla Firefox.
  - **Compactadores:** 7-Zip e WinRAR.
  - **Jogos & Comunicacao:** Steam, Epic Games Launcher e Discord.
  - **Midia & Drivers:** VLC media player, Lightshot e Intel Driver & Support Assistant.
- Interface visual aprimorada na aba de instalacao de aplicativos com identificacao visual da categoria de cada pacote por badges.
- Flexibilidade no instalador: aplicativos com instaladores proprios ou do GitHub agora podem ser instalados mesmo se o `winget` nao estiver disponivel no sistema operacional.

## Versao 1.3.0

### Nova Aba de Configuracoes (SYNC TOOLS)
- Criada pagina dedicada `PageSettings` sob o grupo SYNC TOOLS, desacoplando o gerenciamento do ciclo de vida da aplicacao da aba de Integracoes.
- Adicionada opcao de **Inicializacao com o Windows** (desativada por padrao) via registro `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, compativel com o executavel portatil.
- Suporte a inicializacao minimizada diretamente na bandeja do sistema com passagem automatica do parametro `--minimized`.
- Migrados os modulos de Modo Segundo Plano (Tray), Gravacao Continua de Logs CSV, Backup/Restauracao em JSON e Auto-Update via GitHub Releases para a nova tela.
- Tela de Integracao mantida 100% focada em Iluminacao RGB (iCUE, OpenRGB, Razer), Servicos de Homelab (Prometheus, MQTT) e Webhooks de Alerta (Gotify, Discord, Telegram).

## Versao 1.2.2

### Auto-Update e Publicacao de Releases
- Publicacao automatica de Releases versionadas no GitHub Actions com base na tag `<Version>` do `ThermoSync.csproj`, gerando tags sem sobrescrever historico.
- Suporte a extracao semantica de versao no `UpdateService` a partir do titulo e corpo da release quando a tag da release for generica (`latest`).

## Versao 1.2.1

### Correcoes de Inicializacao e Estabilidade
- Corrigida falha de `NullReferenceException` ao abrir a aplicacao, causada pelo disparo prematuro do evento `Checked` do seletor de perfis de ventoinhas durante o `InitializeComponent()` antes da instanciacao dos servicos.
- Corrigido icone transparente/invisivel na bandeja do sistema (System Tray), implementando extracao nativa do icone 16x16 diretamente do executavel compilado (`ExtractIconEx`) e copia redundante de `Assets/app.ico` na saida.
- Ajustado fluxo do GitHub Actions para preservar releases historicas de tags versionadas, impedindo sobrescrita acidental via `--clobber`.

## Versao 1.2.0

### Reorganizacao Estrutural de Pastas
- Migracao de mais de 70 arquivos soltos na raiz para uma arquitetura modular por camadas: `Benchmarks/`, `Hardware/`, `Models/`, `Services/`, `UI/` e `Utils/`.
- Preservacao do historico do Git via `git mv` e compatibilidade total com o globbing automatico do SDK do .NET 8.

### Auto-Update via GitHub Releases
- Implementado servico de atualizacao in-app (`Services/UpdateService.cs`) que consulta releases oficiais no GitHub.
- Download direto do executavel compilado e execucao de helper script desacoplado para substituicao do binario em execucao, contornando o bloqueio de arquivo nativo do Windows.

### Historico Continuo de Telemetria (Logs CSV)
- Adicionado `Services/TelemetryLogger.cs` para gravacao assincrona e nao-bloqueante de telemetria em arquivos CSV rotativos diarios (`telemetry-YYYY-MM-DD.csv`).
- Retencao e limpeza automatica de logs anteriores a 7 dias.

### Alerta de Memoria RAM
- Integrada verificacao de consumo de memoria RAM no `CheckAlerts()` contra o limite configurado (`AlertThresholdRamPct`), com notificacoes via webhooks (Discord, Gotify, Telegram) e balao de bandeja.

### Backup e Restauracao de Configuracoes
- Implementadas opcoes de exportacao e importacao de arquivo JSON em SYNC INTEGRATION para backup portavel das configuracoes e integracoes do sistema.

### Graficos Inline no Dashboard
- Adicionados mini-graficos vetoriais (sparklines) com curvas de tendencia para CPU, GPU e RAM nos ultimos 5 minutos no Dashboard principal.

### Perfis de Refrigeracao por Jogo
- Suporte a definicao de perfil de ventoinha (Quiet, Balanced, Performance, Extreme) em cada cartao do SYNC GAMES, com aplicacao automatica no inicio da partida e restauracao automatica ao finalizar.

### Correcao de Estabilidade
- Corrigida liberacao de handle GDI (`DestroyIcon`) no encerramento do `Services/TrayManager.cs`.

## Versao 1.1.0

### Integracao Homelab e Automacao
- Novo exportador nativo Prometheus no endpoint `/metrics` (porta 9182) para coleta e dashboards no Grafana.
- Publicador MQTT integrado (MQTT 3.1.1) com suporte a Home Assistant MQTT Auto-Discovery para criacao automatica de sensores no dashboard.
- Painel de controle dedicado em SYNC INTEGRATION para ativacao, portas e brokers.

### Exportacao de Relatorio em LaTeX
- Novo formato de exportacao `.tex` utilizando `booktabs`, `tabularx` e `xcolor` para documentacao tecnica e academica de engenharia.
- Manutencao integral dos formatos HTML e JSON existentes.

### Correcao de Execucao do winget e Driver PawnIO
- Implementada busca em cascata de caminhos absolutos do `winget.exe` (PATH, LocalAppData, UserProfile elevado e WindowsApps nativo).
- Invocacao do winget com caminho absoluto no terminal, corrigindo o erro de comando nao reconhecido em ambientes elevados por UAC.
- Adicionado fallback inteligente para download direto do instalador oficial no GitHub do PawnIO quando o winget nao estiver presente no sistema.

### Otimizacao do Binario e Compilacao Limpa
- Ativada compressao nativa Single-File no `ThermoSync.csproj`, reduzindo o tamanho do executavel de ~197 MB para ~65-85 MB.
- Ajustado o script `publicar.bat` para gerar a distribuicao na pasta `dist\` dentro da raiz do projeto.
- Corrigidos todos os avisos de nulidade estatica do compilador (CS8600, CS8621, CS8625, CS0649).

## Versao 1.0.0

### SYNC TOOLS - Inicializacao
- Listagem de programas iniciados com o Windows a partir do registro (HKCU/HKLM, 32 e 64 bits) e pastas de inicializacao.
- Controle individual para ativar ou desativar itens via chaves StartupApproved.
- Opcao de remocao com backup para restauracao reversivel.

### SYNC TOOLS - Instalar Apps
- Integracao com Windows Package Manager (winget) para instalacao automatizada e silenciosa de utilitarios essenciais (Steam, Chrome, Discord, Lightshot, 7-Zip, WinRAR, VLC).
- Deteccao automatica de instalacao previa de pacotes.

### SYNC MAKER - Portas COM e Drivers Seriais
- Utilitario de diagnostico e liberacao de portas COM travadas ou orfas (dispositivos fantasma).
- Deteccao de chips conversores serial-USB (CH340/CH341, CP2102/CP210x, FTDI, Prolific PL2303, Arduino).
- Instalacao offline de drivers assinados homologados embutidos no binario.
- Gerenciamento de servicos auxiliares e liberacao de portas bloqueadas para a Arduino IDE.

### SYNC BENCH - Ray Tracing em GPU (Direct3D 12 / DXR 1.1)
- Benchmark dedicado em DXR 1.1 utilizando compute shaders com raios inline em hardware compativel.
- Cargas com iluminacao global, sombras suaves e reflexos iterativos sobre 4.000 primitivas dinamicas.
- Metricas baseadas em mediana de 3 passagens com medicao direta via hardware timestamps e verificacao de desvio padrao.

### Overlay de Telemetria Dinamico
- Leitura de taxa de quadros e tempo de apresentacao via Event Tracing for Windows (ETW) sem injecao de DLL no processo-alvo.
- Suporte a multiplos monitores com sincronizacao automatica com a janela do jogo em foco.
- Selecao granular de telemetria exibida (metricas de CPU, GPU, VRAM, RAM, limitadores termicos e PerfCap).

### SYNC GAMES
- Deteccao de bibliotecas Steam, Epic Games, GOG e executaveis manuais.
- Perfis de execucao com prioridade de processo, plano de energia dedicado e injecao de parametros via VDF para Steam.

### Otimizacao de Inicializacao
- Inicializacao assincrona e paralela dos subsistemas de WMI, NVML e sensores de hardware.
- Reducao do tempo de apresentacao da interface para menos de 0,5 segundo.
