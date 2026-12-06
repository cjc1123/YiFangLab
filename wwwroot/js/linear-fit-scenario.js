(() => {
    const toggle = document.querySelector('[data-fit-scenario-toggle]');
    const toggleLabel = toggle.querySelector('[data-fit-scenario-toggle-label]');
    const scenario = document.getElementById('fit-scenario');
    const workspace = document.getElementById('fit-workspace');
    const turns = [...scenario.querySelectorAll('[data-fit-scenario-turn]')];
    const finish = scenario.querySelector('[data-fit-scenario-finish]');
    const enter = scenario.querySelector('[data-fit-scenario-enter]');
    const announcement = scenario.querySelector('[data-fit-scenario-announcement]');
    const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
    let nextTurnTimer;
    let scrollBeforePlaying = 0;

    function revealTurn(index) {
        if (index === turns.length) {
            finish.classList.add('is-complete');
            return;
        }

        const turn = turns[index];
        const speaker = turn.querySelector('[data-fit-scenario-speaker]').textContent;
        const text = turn.querySelector('[data-fit-scenario-text]').textContent;
        turn.classList.add('is-visible');
        announcement.textContent = `${speaker}：${text}`;
        const readingTime = Math.max(900, 250 + text.length * 30);
        nextTurnTimer = window.setTimeout(() => revealTurn(index + 1), readingTime);
    }

    function showScenario(open) {
        scenario.inert = !open;
        scenario.classList.toggle('is-open', open);
        toggle.setAttribute('aria-expanded', String(open));
        toggleLabel.textContent = open ? '收起情景' : '情景引入';
    }

    toggle.addEventListener('click', () => {
        if (!scenario.inert) {
            window.clearTimeout(nextTurnTimer);
            showScenario(false);
            return;
        }

        scrollBeforePlaying = window.scrollY;
        announcement.textContent = '';
        for (const turn of turns) {
            turn.classList.remove('is-visible');
        }
        finish.classList.remove('is-complete');
        showScenario(true);

        if (reducedMotion.matches) {
            for (const turn of turns) {
                turn.classList.add('is-visible');
            }
            finish.classList.add('is-complete');
        } else {
            revealTurn(0);
        }
    });

    enter.addEventListener('click', async () => {
        const scrollTop = scrollBeforePlaying;
        workspace.focus({ preventScroll: true });
        showScenario(false);
        await Promise.allSettled(scenario.getAnimations().map(animation => animation.finished));
        if (scenario.inert) {
            window.scrollTo(0, scrollTop);
        }
    });

    toggle.hidden = false;
})();
