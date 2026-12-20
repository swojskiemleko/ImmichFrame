<script lang="ts">
	import { mdiChevronLeft, mdiChevronRight, mdiPause, mdiPlay, mdiInformationOutline } from '@mdi/js';
	import Icon from '../icon.svelte';
	import { ProgressBarStatus } from '../progress-bar.types';

	interface Props {
		status: ProgressBarStatus;
		infoVisible: boolean;
		next: () => void;
		back: () => void;
		pause: () => void;
		showInfo: () => void;
	}

	let { status, infoVisible, next, back, pause, showInfo }: Props = $props();

	const HIDE_AFTER_MS = 8000;
	let open = $state(false);
	let hideTimer: number | undefined;
	const paused = $derived(status == ProgressBarStatus.Paused);

	function arm() {
		clearTimeout(hideTimer);
		hideTimer = window.setTimeout(() => (open = false), HIDE_AFTER_MS);
	}

	function reveal() {
		open = true;
		arm();
	}

	function run(action: () => void) {
		return (event: MouseEvent) => {
			event.stopPropagation();
			action();
			arm();
		};
	}

	function onKey(event: KeyboardEvent) {
		const map: Record<string, () => void> = {
			ArrowRight: next,
			ArrowLeft: back,
			' ': pause,
			i: showInfo
		};
		const action = map[event.key];
		if (action) {
			event.preventDefault();
			action();
		}
	}
</script>

<svelte:window onkeydown={onKey} />

{#if !infoVisible}
	{#if open}
		<div class="family-controls" role="presentation" onclick={() => (open = false)}>
			<div class="row">
				<button class="side" onclick={run(back)}>
					<Icon path={mdiChevronLeft} size="5.5vh" title="" />Poprzednie
				</button>
				<button class="main" onclick={run(pause)}>
					<Icon path={paused ? mdiPlay : mdiPause} size="6vh" title="" />{paused ? 'Wznów' : 'Pauza'}
				</button>
				<button class="side" onclick={run(next)}>
					<Icon path={mdiChevronRight} size="5.5vh" title="" />Następne
				</button>
			</div>
			<button
				class="info"
				onclick={(e) => {
					e.stopPropagation();
					open = false;
					showInfo();
				}}
			>
				<Icon path={mdiInformationOutline} size="4vh" title="" />Szczegóły zdjęcia
			</button>
			<span class="hint">Dotknij gdziekolwiek, aby ukryć</span>
		</div>
	{:else}
		<button class="family-tap" aria-label="Pokaż przyciski" onclick={reveal}></button>
	{/if}
{/if}

<style>
	.family-tap {
		position: fixed;
		inset: 0;
		z-index: 20;
		background: transparent;
		border: 0;
		cursor: pointer;
	}
	.family-controls {
		position: fixed;
		inset: 0;
		z-index: 30;
		background: rgb(14 10 7 / 0.62);
		display: flex;
		flex-direction: column;
		align-items: center;
		justify-content: center;
		gap: 3.5vh;
		font-family: 'Figtree Variable', 'Overpass', sans-serif;
		color: #faf3e8;
	}
	.row {
		display: flex;
		align-items: center;
		gap: 3.5vh;
	}
	button {
		font-family: inherit;
		border: 0;
		cursor: pointer;
		display: flex;
		flex-direction: column;
		align-items: center;
		justify-content: center;
		gap: 1vh;
		font-weight: 600;
	}
	.side {
		width: 25vh;
		height: 16.5vh;
		border-radius: 3.5vh;
		background: rgb(250 243 232 / 0.16);
		color: #faf3e8;
		font-size: 3.5vh;
	}
	.main {
		width: 27.5vh;
		height: 19vh;
		border-radius: 4vh;
		background: #faf3e8;
		color: #2a211a;
		font-size: 3.75vh;
		font-weight: 700;
	}
	.info {
		flex-direction: row;
		height: 11.5vh;
		padding: 0 4vh;
		border-radius: 3vh;
		border: 2px solid rgb(250 243 232 / 0.35);
		background: rgb(250 243 232 / 0.12);
		color: #faf3e8;
		font-size: 3.5vh;
	}
	.hint {
		font-size: 3.25vh;
		color: #e8d9c3;
	}
	button:focus-visible {
		outline: 3px solid #faf3e8;
		outline-offset: 3px;
	}
</style>
