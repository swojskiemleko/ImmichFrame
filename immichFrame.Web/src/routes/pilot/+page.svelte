<script lang="ts">
	import '@fontsource-variable/figtree';
	import * as api from '$lib/index';
	import { onMount } from 'svelte';
	import { genitive, lata } from '$lib/components/elements/family/polish';
	import { page } from '$app/state';
	import { authSecretStore } from '$lib/stores/persist.store';
	import { get } from 'svelte/store';

	// The link sent to the family carries ?authsecret=…; remember it like the frame does.
	const linkSecret = page.url.searchParams.get('authsecret');
	if (linkSecret && linkSecret !== get(authSecretStore)) authSecretStore.set(linkSecret);
	api.init();

	type Frame = {
		id: string;
		name: string | null;
		online: boolean;
		secondsAgo: number;
		assetId: string | null;
		paused: boolean;
		screenOff: boolean;
	};
	type Person = { id: string; name: string; birthDate: string | null };

	const headers = () => ({ ...((api.defaults.headers as Record<string, string>) ?? {}) });

	let tab = $state<'pilot' | 'rodzina'>('pilot');
	let frames = $state<Frame[]>([]);
	let selectedId = $state<string | null>(null);
	let people = $state<Person[]>([]);
	let loadError = $state(false);
	let owner = $state<{ name: string } | null>(null);
	let ownerFor = '';
	let liked = $state(false);
	let toast = $state('');
	let toastTimer: number | undefined;
	let confirmingOff = $state(false);
	let brightness = $state(70);

	const frame = $derived(frames.find((f) => f.id === selectedId) ?? frames[0] ?? null);
	const frameLabel = (f: Frame | null) => (f ? (f.name ?? `Ramka ${f.id.slice(0, 4)}`) : '');
	const frameStatus = (f: Frame) =>
		!f.online
			? lastSeenText(f.secondsAgo)
			: f.screenOff
				? 'ekran wyłączony'
				: f.paused
					? 'wstrzymana'
					: 'włączona';

	function lastSeenText(s: number) {
		if (s < 3600) return `bez połączenia od ${Math.max(1, Math.round(s / 60))} min`;
		if (s < 86400) return `bez połączenia od ${Math.round(s / 3600)} godz.`;
		return `bez połączenia od ${Math.round(s / 86400)} dni`;
	}

	function say(text: string) {
		toast = text;
		clearTimeout(toastTimer);
		toastTimer = window.setTimeout(() => (toast = ''), 5000);
	}

	async function loadFrames() {
		try {
			const res = await fetch('/api/Remote/Frames', { headers: headers() });
			if (!res.ok) throw new Error();
			frames = await res.json();
			loadError = false;
			if (!selectedId || !frames.some((f) => f.id === selectedId)) {
				selectedId = localStorage.getItem('pilot.frame') ?? frames[0]?.id ?? null;
			}
		} catch {
			loadError = true;
		}
	}

	async function loadPeople() {
		try {
			const res = await fetch('/api/Remote/People', { headers: headers() });
			if (res.ok) people = await res.json();
		} catch {
			// people are optional
		}
	}

	$effect(() => {
		const id = frame?.assetId;
		if (!id || id === ownerFor) return;
		ownerFor = id;
		liked = false;
		owner = null;
		fetch(`/api/Asset/${id}/Owner?clientIdentifier=pilot`, { headers: headers() })
			.then((r) => (r.ok ? r.json() : null))
			.then((o) => {
				if (ownerFor === id) owner = o?.name ? { name: o.name } : null;
			})
			.catch(() => {});
	});

	async function command(action: string, value?: number) {
		if (!frame) return;
		const q = new URLSearchParams({ action });
		if (value !== undefined) q.set('value', String(value));
		await fetch(`/api/Remote/Frames/${encodeURIComponent(frame.id)}/Command?${q}`, {
			method: 'POST',
			headers: headers()
		});
		setTimeout(loadFrames, 3500);
	}

	async function toggleLike() {
		if (!frame?.assetId) return;
		const next = !liked;
		const res = await fetch(`/api/Remote/Favorite?assetId=${frame.assetId}&favorite=${next}`, {
			method: 'POST',
			headers: headers()
		});
		if (!res.ok) {
			say('Nie udało się. To zdjęcie należy do kogoś innego.');
			return;
		}
		liked = next;
		say(next ? 'Dodane do ulubionych, będzie wracać częściej' : 'Usunięte z ulubionych');
	}

	function cycleFrame() {
		if (frames.length < 2) return;
		const i = frames.findIndex((f) => f.id === frame?.id);
		selectedId = frames[(i + 1) % frames.length].id;
		localStorage.setItem('pilot.frame', selectedId);
		confirmingOff = false;
	}

	async function rename(f: Frame) {
		const name = prompt('Nazwa ramki (np. „Salon Ewy i Marka”)', f.name ?? '');
		if (name === null) return;
		await fetch(`/api/Remote/Frames/${encodeURIComponent(f.id)}/Name?name=${encodeURIComponent(name)}`, {
			method: 'POST',
			headers: headers()
		});
		loadFrames();
	}

	let brightnessTimer: number | undefined;
	function setBrightness(v: number) {
		brightness = v;
		clearTimeout(brightnessTimer);
		brightnessTimer = window.setTimeout(() => command('brightness', v / 100), 400);
	}

	// Birthdays
	const today = new Date();
	const birthdays = $derived(
		people
			.filter((p) => p.birthDate)
			.map((p) => {
				const born = new Date(p.birthDate!);
				let next = new Date(today.getFullYear(), born.getMonth(), born.getDate());
				const startOfToday = new Date(today.getFullYear(), today.getMonth(), today.getDate());
				if (next < startOfToday) next = new Date(today.getFullYear() + 1, born.getMonth(), born.getDate());
				const days = Math.round((next.getTime() - startOfToday.getTime()) / 86400000);
				return { ...p, next, days, turns: next.getFullYear() - born.getFullYear() };
			})
			.sort((a, b) => a.days - b.days)
	);
	const withoutBirthday = $derived(people.filter((p) => !p.birthDate));
	const MONTHS_GEN = ['stycznia', 'lutego', 'marca', 'kwietnia', 'maja', 'czerwca', 'lipca', 'sierpnia', 'września', 'października', 'listopada', 'grudnia'];
	const dayText = (d: Date) => `${d.getDate()} ${MONTHS_GEN[d.getMonth()]}`;
	const inDays = (n: number) => (n === 0 ? 'dziś!' : n === 1 ? 'jutro' : `za ${n} dni`);

	const immichUrl = typeof location !== 'undefined' ? `${location.protocol}//${location.hostname}:2283` : '';

	onMount(() => {
		loadFrames();
		loadPeople();
		const t = setInterval(loadFrames, 4000);
		return () => clearInterval(t);
	});
</script>

<svelte:head>
	<title>Pilot ramki</title>
	<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover" />
	<meta name="theme-color" content="#1c1b19" />
</svelte:head>

<div class="page">
	<main>
		{#if tab === 'pilot'}
			{#if loadError}
				<p class="note error">Nie mogę połączyć się z serwerem ramek. Sprawdź internet w telefonie.</p>
			{:else if !frame}
				<h1>Pilot</h1>
				<p class="note">Nie widzę jeszcze żadnej ramki. Włącz ramkę i poczekaj kilka sekund.</p>
			{:else}
				<div class="bezel">
					<div class="screen">
						{#if frame.assetId && !frame.screenOff}
							<img src={`/api/Asset/${frame.assetId}/Asset?clientIdentifier=pilot&assetType=IMAGE`} alt="Zdjęcie wyświetlane teraz na ramce" />
						{:else}
							<div class="off">{frame.screenOff ? 'Ekran wyłączony' : 'Brak zdjęcia'}</div>
						{/if}
						{#if owner && !frame.screenOff}
							<span class="chip">od {genitive(owner.name)}</span>
						{/if}
					</div>
					<div class="transport" class:disabled={!frame.online}>
						<button aria-label="Poprzednie zdjęcie" disabled={!frame.online} onclick={() => command('previous')}>
							<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M15 6l-6 6 6 6" /></svg>
						</button>
						<button class="play" disabled={!frame.online} onclick={() => command(frame.paused ? 'play' : 'pause')}>
							{frame.paused ? 'Wznów' : 'Pauza'}
						</button>
						<button aria-label="Następne zdjęcie" disabled={!frame.online} onclick={() => command('next')}>
							<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 6l6 6-6 6" /></svg>
						</button>
					</div>
				</div>

				{#if !frame.online}
					<p class="note warn" role="status">
						{frameLabel(frame)} jest {lastSeenText(frame.secondsAgo)}. Przyciski zadziałają, gdy wróci.
					</p>
				{/if}

				<div class="actions" class:disabled={!frame.online}>
					<button disabled={!frame.online || !frame.assetId} aria-pressed={liked} class:on={liked} onclick={toggleLike}>
						<svg viewBox="0 0 24 24" aria-hidden="true" class:filled={liked}
							><path d="M12 20s-7-4.4-7-10a4 4 0 0 1 7-2.6A4 4 0 0 1 19 10c0 5.6-7 10-7 10z" /></svg
						>Lubię
					</button>
				</div>

				<div class="rows" class:disabled={!frame.online}>
					<label class="row slider">
						<span class="row-top"><span>Jasność</span><b>{brightness}%</b></span>
						<input
							type="range"
							min="10"
							max="100"
							value={brightness}
							disabled={!frame.online}
							oninput={(e) => setBrightness(Number((e.target as HTMLInputElement).value))}
						/>
					</label>
					{#if frame.screenOff}
						<button class="row" disabled={!frame.online} onclick={() => command('on')}><b>Włącz ekran teraz</b><span class="chev">›</span></button>
					{:else if confirmingOff}
						<div class="row confirm">
							<span>Wyłączyć ekran w „{frameLabel(frame)}”? Włączysz go tutaj z powrotem.</span>
							<div class="pair">
								<button class="ghost" onclick={() => (confirmingOff = false)}>Anuluj</button>
								<button
									class="solid"
									onclick={() => {
										confirmingOff = false;
										command('off');
										say('Ekran wyłączony');
									}}>Wyłącz</button
								>
							</div>
						</div>
					{:else}
						<button class="row" disabled={!frame.online} onclick={() => (confirmingOff = true)}>Wyłącz ekran<span class="chev">›</span></button>
					{/if}
				</div>
			{/if}
		{:else}
			<h1>Rodzina</h1>
			{#if birthdays.length}
				{@const first = birthdays[0]}
				<div class="countdown">
					<img class="face big" src={`/api/Remote/People/${first.id}/Thumbnail`} alt={first.name} />
					<span class="num">{first.days === 0 ? 'dziś' : first.days}</span>
					<span class="cd-text"
						><b>{first.days === 0 ? `Dziś urodziny ${genitive(first.name)}` : `${first.days === 1 ? 'dzień' : 'dni'} do urodzin ${genitive(first.name)}`}</b
						>{dayText(first.next)} ramki pokażą zdjęcia {genitive(first.name)}</span
					>
				</div>
			{/if}

			<h2>Osoby</h2>
			{#if !people.length}
				<p class="note">
					Nie ma jeszcze nazwanych osób. W Immichu otwórz „Osoby”, nadaj imię i wpisz datę urodzenia, a ramki będą świętować urodziny.
				</p>
			{/if}
			<ul class="list">
				{#each birthdays as p (p.id)}
					<li>
						<img class="face" src={`/api/Remote/People/${p.id}/Thumbnail`} alt="" />
						<span class="grow"><b>{p.name}</b><small>{dayText(p.next)} · skończy {p.turns} {lata(p.turns)}</small></span>
						<span class="when" class:soon={p.days <= 14}>{inDays(p.days)}</span>
					</li>
				{/each}
				{#each withoutBirthday as p (p.id)}
					<li>
						<img class="face" src={`/api/Remote/People/${p.id}/Thumbnail`} alt="" />
						<span class="grow"><b>{p.name}</b><small>brak daty urodzenia</small></span>
					</li>
				{/each}
			</ul>

			<h2>Ramki</h2>
			<ul class="list">
				{#each frames as f (f.id)}
					<li>
						<span class="dot" class:online={f.online}></span>
						<span class="grow"><b>{frameLabel(f)}</b><small>{frameStatus(f)}</small></span>
						<button class="link" onclick={() => rename(f)}>Nazwij</button>
					</li>
				{/each}
			</ul>
		{/if}
	</main>

	{#if toast}
		<div class="toast" role="status">{toast}</div>
	{/if}

	{#if tab === 'pilot' && frame}
		<button class="framebar" onclick={cycleFrame} aria-label={`Zmień ramkę, teraz ${frameLabel(frame)}`}>
			<span class="dot" class:online={frame.online}></span>
			<span class="grow"><b>{frameLabel(frame)}</b> <span class="muted">· {frameStatus(frame)}</span></span>
			{#if frames.length > 1}<span class="link">Zmień</span>{/if}
		</button>
	{/if}

	<nav>
		<button class:current={tab === 'pilot'} onclick={() => (tab = 'pilot')}>Pilot</button>
		<a class="add" href={immichUrl} target="_blank" rel="noopener">+ Dodaj zdjęcia</a>
		<button class:current={tab === 'rodzina'} onclick={() => (tab = 'rodzina')}>Rodzina</button>
	</nav>
</div>

<style>
	:global(html),
	:global(body) {
		background: #f4f2ed !important;
	}
	.page {
		min-height: 100dvh;
		background: #f4f2ed;
		color: #1c1b19;
		font-family: 'Figtree Variable', system-ui, sans-serif;
		padding-bottom: 160px;
	}
	main {
		max-width: 480px;
		margin: 0 auto;
		padding: 22px 20px 0;
		display: flex;
		flex-direction: column;
	}
	h1 {
		font-size: 30px;
		font-weight: 800;
		letter-spacing: -0.5px;
		margin: 0 0 6px;
	}
	h2 {
		font-size: 15px;
		font-weight: 800;
		margin: 22px 0 4px;
		color: #55524c;
	}
	button {
		font-family: inherit;
		cursor: pointer;
	}
	button:disabled {
		cursor: not-allowed;
	}
	button:focus-visible,
	a:focus-visible {
		outline: 2px solid #1c1b19;
		outline-offset: 2px;
	}
	.note {
		font-size: 15px;
		line-height: 1.45;
		color: #55524c;
	}
	.note.warn,
	.note.error {
		color: #8a3b12;
	}
	.bezel {
		border-radius: 14px;
		background: #1c1b19;
		padding: 10px 10px 0;
		box-shadow: 0 10px 24px rgb(28 27 25 / 0.18);
	}
	.screen {
		position: relative;
		aspect-ratio: 16 / 10;
		border-radius: 4px;
		overflow: hidden;
		background: #3a3833;
	}
	.screen img {
		width: 100%;
		height: 100%;
		object-fit: cover;
		display: block;
	}
	.off {
		position: absolute;
		inset: 0;
		display: flex;
		align-items: center;
		justify-content: center;
		color: #9c978e;
		font-weight: 600;
		background: #0e0d0c;
	}
	.chip {
		position: absolute;
		left: 8px;
		bottom: 8px;
		padding: 5px 12px;
		border-radius: 999px;
		background: rgb(14 13 12 / 0.72);
		color: #f4f2ed;
		font-size: 14px;
		font-weight: 700;
	}
	.transport {
		display: flex;
		align-items: center;
		justify-content: space-between;
		height: 64px;
	}
	.transport button {
		width: 64px;
		height: 56px;
		border: 0;
		background: transparent;
	}
	.transport svg {
		width: 26px;
		height: 26px;
		fill: none;
		stroke: #f4f2ed;
		stroke-width: 2;
		stroke-linecap: round;
	}
	.transport .play {
		width: auto;
		min-width: 120px;
		height: 44px;
		border-radius: 999px;
		background: #f4f2ed;
		color: #1c1b19;
		font-size: 15px;
		font-weight: 800;
	}
	.disabled {
		opacity: 0.4;
	}
	.actions {
		display: flex;
		margin-top: 16px;
		border-top: 1px solid #dcd8cf;
		border-bottom: 1px solid #dcd8cf;
	}
	.actions button {
		flex: 1;
		min-height: 56px;
		border: 0;
		background: transparent;
		color: #1c1b19;
		font-size: 16px;
		font-weight: 600;
		display: flex;
		align-items: center;
		justify-content: center;
		gap: 8px;
	}
	.actions button.on {
		color: #a3264f;
		font-weight: 800;
	}
	.actions svg {
		width: 20px;
		height: 20px;
		fill: none;
		stroke: currentColor;
		stroke-width: 1.9;
	}
	.actions svg.filled {
		fill: currentColor;
	}
	.rows {
		display: flex;
		flex-direction: column;
	}
	.row {
		display: flex;
		align-items: center;
		justify-content: space-between;
		min-height: 56px;
		padding: 0 2px;
		border: 0;
		border-bottom: 1px solid #dcd8cf;
		background: transparent;
		color: #1c1b19;
		font-size: 16px;
		text-align: left;
	}
	.row.slider {
		flex-direction: column;
		align-items: stretch;
		gap: 4px;
		padding: 12px 2px 10px;
	}
	.row-top {
		display: flex;
		justify-content: space-between;
	}
	.row input[type='range'] {
		width: 100%;
		height: 32px;
		margin: 0;
		accent-color: #1c1b19;
	}
	.row.confirm {
		flex-direction: column;
		align-items: stretch;
		gap: 10px;
		padding: 12px 2px;
		font-size: 15px;
		line-height: 1.4;
	}
	.pair {
		display: flex;
		gap: 10px;
	}
	.pair button {
		flex: 1;
		min-height: 46px;
		border-radius: 999px;
		font-size: 15px;
		font-weight: 700;
	}
	.ghost {
		border: 1px solid #c9c4b9;
		background: transparent;
		color: #1c1b19;
	}
	.solid {
		border: 0;
		background: #1c1b19;
		color: #f4f2ed;
	}
	.chev {
		color: #8c877d;
	}
	.countdown {
		display: flex;
		align-items: center;
		gap: 14px;
		margin-top: 14px;
		padding: 14px 0 16px;
		border-top: 2px solid #1c1b19;
		border-bottom: 1px solid #dcd8cf;
	}
	.num {
		font-size: 60px;
		font-weight: 800;
		line-height: 0.9;
		letter-spacing: -2px;
		font-variant-numeric: tabular-nums;
	}
	.cd-text {
		display: flex;
		flex-direction: column;
		gap: 2px;
		font-size: 15px;
		color: #55524c;
	}
	.cd-text b {
		font-size: 17px;
		color: #1c1b19;
	}
	.face {
		width: 48px;
		height: 48px;
		border-radius: 50%;
		object-fit: cover;
		background: #e3dfd6;
		flex-shrink: 0;
	}
	.face.big {
		width: 64px;
		height: 64px;
	}
	.list {
		list-style: none;
		margin: 0;
		padding: 0;
	}
	.list li {
		display: flex;
		align-items: center;
		gap: 14px;
		min-height: 72px;
		border-bottom: 1px solid #dcd8cf;
	}
	.grow {
		flex: 1;
		min-width: 0;
		display: flex;
		flex-direction: column;
		gap: 2px;
		font-size: 16px;
	}
	.grow small {
		font-size: 14px;
		color: #55524c;
	}
	.when {
		font-size: 14px;
		color: #55524c;
		white-space: nowrap;
	}
	.when.soon {
		color: #24675a;
		font-weight: 800;
	}
	.dot {
		width: 10px;
		height: 10px;
		border-radius: 50%;
		background: #b4561f;
		flex-shrink: 0;
	}
	.dot.online {
		background: #2f7a4a;
	}
	.link {
		border: 0;
		background: transparent;
		color: #1c1b19;
		font-size: 15px;
		font-weight: 700;
		text-decoration: underline;
		text-underline-offset: 3px;
		min-height: 44px;
	}
	.muted {
		color: #6e6a62;
	}
	.toast {
		position: fixed;
		left: 16px;
		right: 16px;
		bottom: 152px;
		max-width: 448px;
		margin: 0 auto;
		padding: 14px 16px;
		border-radius: 14px;
		background: #1c1b19;
		color: #f4f2ed;
		font-size: 15px;
		box-shadow: 0 8px 20px rgb(28 27 25 / 0.25);
	}
	.framebar {
		position: fixed;
		left: 0;
		right: 0;
		bottom: 76px;
		height: 64px;
		display: flex;
		align-items: center;
		gap: 12px;
		padding: 0 20px;
		border: 0;
		border-top: 1px solid #dcd8cf;
		background: #f4f2ed;
		color: #1c1b19;
		font-size: 16px;
		text-align: left;
	}
	.framebar .grow {
		display: block;
		white-space: nowrap;
		overflow: hidden;
		text-overflow: ellipsis;
	}
	nav {
		position: fixed;
		left: 0;
		right: 0;
		bottom: 0;
		height: 76px;
		display: flex;
		align-items: center;
		justify-content: space-around;
		background: #1c1b19;
		padding-bottom: env(safe-area-inset-bottom);
	}
	nav button {
		min-width: 88px;
		min-height: 48px;
		border: 0;
		background: transparent;
		color: #b9b4aa;
		font-size: 16px;
		font-weight: 600;
	}
	nav button.current {
		color: #f4f2ed;
		font-weight: 800;
		text-decoration: underline;
		text-underline-offset: 6px;
		text-decoration-thickness: 2px;
	}
	nav .add {
		min-width: 120px;
		height: 48px;
		padding: 0 18px;
		border-radius: 999px;
		background: #f4f2ed;
		color: #1c1b19;
		font-size: 16px;
		font-weight: 800;
		display: flex;
		align-items: center;
		justify-content: center;
		text-decoration: none;
	}
</style>
