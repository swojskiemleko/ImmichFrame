<script lang="ts">
	import * as api from '$lib/index';
	import { onMount } from 'svelte';
	import { format } from 'date-fns';
	import { pl } from 'date-fns/locale';
	import { thumbHashToAverageRGBA } from 'thumbhash';
	import { configStore } from '$lib/stores/config.store';
	import { clientIdentifierStore } from '$lib/stores/persist.store';
	import { genitive, monthYear, temperature, yearsAgo, age } from './polish';
	import '@fontsource/young-serif';

	interface Props {
		asset: api.AssetResponseDto | undefined;
	}

	let { asset }: Props = $props();

	type Owner = { name: string; hasAvatar: boolean };
	const owners = new Map<string, Promise<Owner | null>>();

	let now = $state(new Date());
	let weather = $state<api.IWeather | null>(null);
	let owner = $state<Owner | null>(null);
	let placeVisible = $state(true);
	let placeTimer: number | undefined;

	// ?familyPreview=memory|birthday shows the special screens without real data (for testing).
	const preview = typeof location !== 'undefined' ? new URLSearchParams(location.search).get('familyPreview') : null;

	const photoDate = $derived.by(() => {
		const raw = asset?.exifInfo?.dateTimeOriginal ?? asset?.localDateTime;
		return raw ? new Date(raw) : null;
	});

	// Memories come from the server with a description like "3 years ago".
	const memoryYears = $derived.by(() => {
		if (preview === 'memory') return 3;
		const desc = asset?.exifInfo?.description ?? '';
		if (!/^\d+ years? ago$/.test(desc) || !photoDate) return null;
		return now.getFullYear() - photoDate.getFullYear();
	});

	type Celebrant = { name: string; age: number | null };
	const celebrant = $derived.by((): Celebrant | null => {
		if (preview === 'birthday') return { name: 'Ola', age: 27 };
		for (const person of asset?.people ?? []) {
			if (!person.birthDate || !person.name) continue;
			const born = new Date(person.birthDate);
			if (born.getDate() === now.getDate() && born.getMonth() === now.getMonth()) {
				return { name: person.name, age: now.getFullYear() - born.getFullYear() };
			}
		}
		return null;
	});

	// Title card: 6 s when a memory starts, 10 s on each birthday photo.
	let cardVisible = $state(false);
	let cardTimer: number | undefined;
	let lastMemoryKey = '';
	$effect(() => {
		const id = asset?.id;
		const years = memoryYears;
		const bday = celebrant;
		clearTimeout(cardTimer);
		if (!id) return;
		if (bday) {
			cardVisible = true;
			cardTimer = window.setTimeout(() => (cardVisible = false), 10000);
		} else if (years !== null && `${years}` !== lastMemoryKey) {
			lastMemoryKey = `${years}`;
			cardVisible = true;
			cardTimer = window.setTimeout(() => (cardVisible = false), 6000);
		} else {
			if (years === null) lastMemoryKey = '';
			cardVisible = false;
		}
	});

	const dateText = $derived(format(now, 'EEEE, d MMMM', { locale: pl }));
	const timeText = $derived(format(now, 'HH:mm'));

	const where = $derived.by(() => {
		if (!asset) return '';
		const parts: string[] = [];
		const city = asset.exifInfo?.city;
		if (city) parts.push(city);
		const raw = asset.exifInfo?.dateTimeOriginal ?? asset.localDateTime;
		if (raw) parts.push(monthYear(new Date(raw)));
		return parts.join(' · ');
	});

	// Bright photos (snow, sky, beach) need a stronger shade behind the text.
	const shade = $derived.by(() => {
		const hash = asset?.thumbhash;
		if (!hash) return 0.6;
		try {
			const bytes = Uint8Array.from(atob(hash), (c) => c.charCodeAt(0));
			const { r, g, b } = thumbHashToAverageRGBA(bytes);
			const luminance = 0.2126 * r + 0.7152 * g + 0.0722 * b;
			return Math.min(0.85, Math.max(0.45, 0.3 + luminance * 0.6));
		} catch {
			return 0.6;
		}
	});

	const avatarUrl = $derived(
		asset
			? `/api/Asset/${asset.id}/OwnerAvatar?clientIdentifier=${encodeURIComponent($clientIdentifierStore)}`
			: ''
	);

	function loadOwner(a: api.AssetResponseDto): Promise<Owner | null> {
		const key = a.ownerId;
		if (!owners.has(key)) {
			owners.set(
				key,
				fetch(`/api/Asset/${a.id}/Owner?clientIdentifier=${encodeURIComponent($clientIdentifierStore)}`, {
					headers: (api.defaults.headers as Record<string, string>) ?? {}
				})
					.then((r) => (r.ok ? r.json() : null))
					.then((u) => (u?.name ? { name: u.name as string, hasAvatar: !!u.hasAvatar } : null))
					.catch(() => null)
			);
		}
		return owners.get(key)!;
	}

	$effect(() => {
		const current = asset;
		placeVisible = true;
		clearTimeout(placeTimer);
		placeTimer = window.setTimeout(() => (placeVisible = false), 6000);
		if (!current) {
			owner = null;
			return;
		}
		loadOwner(current).then((o) => {
			if (asset?.id === current.id) owner = o;
		});
	});

	async function getWeather() {
		try {
			const res = await api.getWeather({ clientIdentifier: $clientIdentifierStore });
			if (res.status === 200) weather = res.data;
		} catch {
			// weather is optional
		}
	}

	onMount(() => {
		const tick = setInterval(() => (now = new Date()), 1000);
		getWeather();
		const weatherTick = setInterval(getWeather, 10 * 60 * 1000);
		return () => {
			clearInterval(tick);
			clearInterval(weatherTick);
			clearTimeout(placeTimer);
			clearTimeout(cardTimer);
		};
	});
</script>

<div class="family-shade" style="--shade: {shade}" aria-hidden="true"></div>

<div class="family-card" class:hidden-soft={!cardVisible} aria-hidden={!cardVisible}>
	{#if celebrant}
		<span class="card-lead">Dziś urodziny</span>
		<span class="card-title">{genitive(celebrant.name)}</span>
		{#if celebrant.age !== null && celebrant.age > 0 && celebrant.age < 120}
			<span class="card-line">Kończy {age(celebrant.age)}.</span>
		{/if}
		<span class="card-line">Zadzwońcie do {genitive(celebrant.name)}!</span>
	{:else if memoryYears !== null}
		<span class="card-title">{yearsAgo(memoryYears)}</span>
		{#if where}<span class="card-line">{where}</span>{/if}
	{/if}
</div>

{#if $configStore.showWeatherDescription !== false && weather}
	<div class="family-weather">
		<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" aria-hidden="true"
			><path d="M7 16a4 4 0 0 1 .5-8 5 5 0 0 1 9.6 1.5A3.5 3.5 0 0 1 17 16z"></path></svg
		>
		<span>{temperature(weather.temperature)}</span>
	</div>
{/if}

{#if $configStore.showClock}
	<div class="family-clock">
		<span class="family-date">{dateText}</span>
		<span class="family-time">{timeText}</span>
	</div>
{/if}

{#if asset && owner}
	<div class="family-from">
		<div class="family-from-text">
			<span class="family-from-name"
				>{memoryYears !== null ? `${yearsAgo(memoryYears)} · ` : ''}od {genitive(owner.name)}</span
			>
			{#if celebrant}
				<span class="family-from-where">Dziś urodziny {genitive(celebrant.name)}</span>
			{:else if where}
				<span class="family-from-where" class:hidden-soft={!placeVisible}>{where}</span>
			{/if}
		</div>
		{#if owner.hasAvatar}
			<img class="family-avatar" src={avatarUrl} alt={owner.name} />
		{:else}
			<span class="family-avatar family-initial" aria-hidden="true">{owner.name.slice(0, 1).toUpperCase()}</span>
		{/if}
	</div>
{/if}

<style>
	.family-shade {
		position: fixed;
		inset: 0;
		z-index: 5;
		pointer-events: none;
		background:
			radial-gradient(ellipse 52% 60% at 0% 100%, rgb(14 10 7 / var(--shade)) 0%, rgb(14 10 7 / calc(var(--shade) * 0.55)) 45%, transparent 100%),
			radial-gradient(ellipse 52% 55% at 100% 100%, rgb(14 10 7 / var(--shade)) 0%, rgb(14 10 7 / calc(var(--shade) * 0.55)) 45%, transparent 100%),
			radial-gradient(ellipse 32% 38% at 100% 0%, rgb(14 10 7 / calc(var(--shade) * 0.9)) 0%, transparent 100%);
	}
	.family-weather,
	.family-clock,
	.family-from {
		position: fixed;
		z-index: 10;
		color: #faf3e8;
		font-family: 'Figtree Variable', 'Overpass', sans-serif;
		pointer-events: none;
	}
	.family-weather {
		top: 4vh;
		right: 3.5vw;
		display: flex;
		align-items: center;
		gap: 1.2vh;
		font-size: 7vh;
		font-weight: 600;
		line-height: 1;
		font-variant-numeric: tabular-nums;
	}
	.family-weather svg {
		width: 6vh;
		height: 6vh;
	}
	.family-clock {
		left: 3.75vw;
		bottom: 5vh;
		display: flex;
		flex-direction: column;
		gap: 0.3vh;
	}
	.family-date {
		font-size: 4vh;
		font-weight: 600;
	}
	.family-time {
		font-size: 13vh;
		font-weight: 500;
		line-height: 0.92;
		letter-spacing: -0.01em;
		font-variant-numeric: tabular-nums;
	}
	.family-from {
		right: 3.75vw;
		bottom: 5.5vh;
		display: flex;
		align-items: center;
		gap: 2.2vh;
		max-width: 46vw;
	}
	.family-from-text {
		display: flex;
		flex-direction: column;
		align-items: flex-end;
		gap: 0.6vh;
		min-width: 0;
		text-align: right;
	}
	.family-from-name {
		font-size: 4.25vh;
		font-weight: 700;
		line-height: 1.05;
	}
	.family-from-where {
		font-size: 3.25vh;
		font-weight: 500;
		line-height: 1.2;
		transition: opacity 1.2s cubic-bezier(0.22, 1, 0.36, 1);
	}
	.family-card {
		position: fixed;
		inset: 0;
		z-index: 8;
		pointer-events: none;
		display: flex;
		flex-direction: column;
		justify-content: center;
		gap: 1.6vh;
		padding-left: 6vw;
		color: #faf3e8;
		font-family: 'Figtree Variable', 'Overpass', sans-serif;
		background: linear-gradient(90deg, rgb(20 15 11 / 0.88) 0%, rgb(20 15 11 / 0.7) 38%, rgb(20 15 11 / 0) 68%);
		transition: opacity 1.2s cubic-bezier(0.22, 1, 0.36, 1);
	}
	.card-lead {
		font-size: 6vh;
		font-weight: 600;
		color: #f1e2cc;
	}
	.card-title {
		font-family: 'Young Serif', serif;
		font-size: 17vh;
		line-height: 1;
		letter-spacing: -0.01em;
		max-width: 60vw;
	}
	.card-line {
		font-size: 6vh;
		font-weight: 500;
		line-height: 1.2;
		max-width: 55vw;
	}
	.hidden-soft {
		opacity: 0;
	}
	.family-avatar {
		width: 10vh;
		height: 10vh;
		border-radius: 50%;
		border: 0.5vh solid #faf3e8;
		object-fit: cover;
		flex-shrink: 0;
		background: #2a2622;
	}
	.family-initial {
		display: flex;
		align-items: center;
		justify-content: center;
		box-sizing: border-box;
		font-size: 4.5vh;
		font-weight: 700;
		color: #faf3e8;
		background: #5b4a3c;
	}
	@media (prefers-reduced-motion: reduce) {
		.family-from-where,
		.family-card {
			transition: none;
		}
	}
</style>
