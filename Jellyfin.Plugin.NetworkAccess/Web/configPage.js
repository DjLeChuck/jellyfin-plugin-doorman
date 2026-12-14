const pluginId = '3f6c1d2a-8b4e-4c7a-9e51-6d2b7a9c4e10';
const builtInZones = ['LAN', 'Remote'];
// A version is blocked when it reaches either dimension: the width catches scope releases (1920x800), the
// height narrow ones (1440x1080). 4K is the bucket of the Jellyfin core.
const presets = {
    '4k': { label: '4K', width: 3800, height: 2100 },
    '1080p': { label: '1080p', width: 1800, height: 1000 },
    '720p': { label: '720p', width: 1200, height: 700 }
};
const uhd = presets['4k'];
// Stored values of the server's VideoRangeCategory.
const ranges = ['DolbyVision', 'DolbyVisionWithFallback', 'Hdr10', 'Hlg'];
// Above this many entries a list gets a search box.
const searchThreshold = 8;

const strings = {
    en: {
        intro: 'Restrict what clients see and play, depending on where they connect from and who they are. Rules only restrict: they add up.',
        status: 'Status', loading: 'Loading...', general: 'General',
        enabledAll: 'Apply the restrictions',
        emptyParents: 'Also hide seasons, series and collections with nothing left to show',
        zones: 'Zones',
        zonesHelp: 'LAN and Remote follow the LAN networks set in Dashboard > Networking. A custom zone takes its addresses out of those two.',
        addZone: 'Add a zone', removeZone: 'Remove zone', name: 'Name',
        subnets: 'Addresses or CIDR blocks, separated by commas',
        rules: 'Rules', addRule: 'Add a rule', removeRule: 'Remove rule', newRule: 'New rule', enabled: 'Enabled',
        from: 'When connecting from', who: 'For whom', appliesTo: 'Applies to',
        allExcept: 'Everyone except the selected users', only: 'Only the selected users',
        users: 'Selected users', what: 'What to block',
        hide: 'Hide whole libraries', byVersion: 'Block some versions',
        noResolution: 'None (do not block by resolution)',
        ranges: 'Blocked video ranges (HDR, Dolby Vision)',
        rangesHelp: 'Without Dolby Vision support, a screen shows profile 5 with wrong colors. Other Dolby Vision videos can usually be played as HDR10, HLG or standard video.',
        range_DolbyVision: 'Dolby Vision profile 5', range_DolbyVisionWithFallback: 'Other Dolby Vision', range_Hdr10: 'HDR10 and HDR10+', range_Hlg: 'HLG',
        preset: 'Blocked resolution', andAbove: '{0} and above', custom: 'Custom',
        librariesToHide: 'Libraries to hide', librariesLimit: 'Only in these libraries', limit: 'Only in some libraries',
        none: 'none', search: 'Search',
        width: 'Width from (0: not used)', height: 'Height from (0: not used)',
        noLibrary: 'Select at least one library, otherwise this rule blocks nothing.',
        noZone: 'Select at least one zone, otherwise this rule never applies.',
        noLimit: 'No library selected: the rule applies to all of them.',
        noCriterion: 'Choose a resolution or a video range, otherwise this rule blocks nothing.',
        fixRules: 'A rule limited to libraries needs a resolution or a video range. To hide them whole, choose "Hide whole libraries".',
        unknown: 'Unknown', save: 'Save',
        sumOff: 'disabled', sumHides: 'hides {0}', sumFrom: '{0} blocked', sumOnly: 'only {0}', sumExcept: 'except {0}',
        fixZones: 'Fix the zones before saving.',
        EmptyName: 'Give the zone a name.',
        ReservedName: '{0} is a built-in zone, choose another name.',
        DuplicateName: 'Another zone is already called {0}.',
        NoSubnet: 'Add at least one address or CIDR block.',
        InvalidSubnet: 'Not an address or CIDR block: {0} (examples: 192.168.1.20, 100.64.0.0/10).',
        zoneUnused: 'No enabled rule applies in this zone: clients from these addresses are not restricted.',
        zoneEverything: '{0} covers every address: no client is left in LAN or Remote.',
        preview: 'Preview', previewHelp: 'What a user cannot see from a zone, according to the saved rules.',
        zone: 'Zone', user: 'User', computing: 'Computing...', previewFailed: 'The preview failed, see the server log.',
        movies: 'Movies', series: 'Series', episodes: 'Episodes', otherVideos: 'Other videos',
        removedVersions: 'Versions removed from titles that stay visible',
        hiddenLibraries: 'Hidden libraries', nothingHidden: 'Nothing is hidden.',
        more: '{0} more: use the search to find them.', noMatch: 'No match.',
        healthy: 'All hooks are in place.', unhealthy: 'NOT fully active, clients may see restricted media',
        problems: 'Configuration problems', yourZone: 'You are connected from this zone:'
    },
    fr: {
        intro: 'Limite ce que les clients voient et lisent, selon l\u2019endroit d\u2019o\u00f9 ils se connectent et leur utilisateur. Les r\u00e8gles ne font que restreindre : elles s\u2019additionnent.',
        status: '\u00c9tat', loading: 'Chargement...', general: 'G\u00e9n\u00e9ral',
        enabledAll: 'Appliquer les restrictions',
        emptyParents: 'Masquer aussi les saisons, s\u00e9ries et collections qui n\u2019ont plus rien \u00e0 montrer',
        zones: 'Zones',
        zonesHelp: 'LAN et Remote suivent les r\u00e9seaux LAN r\u00e9gl\u00e9s dans Tableau de bord > R\u00e9seau. Une zone personnalis\u00e9e retire ses adresses de ces deux-l\u00e0.',
        addZone: 'Ajouter une zone', removeZone: 'Supprimer la zone', name: 'Nom',
        subnets: 'Adresses ou blocs CIDR, s\u00e9par\u00e9s par des virgules',
        rules: 'R\u00e8gles', addRule: 'Ajouter une r\u00e8gle', removeRule: 'Supprimer la r\u00e8gle', newRule: 'Nouvelle r\u00e8gle', enabled: 'Active',
        from: 'Lors d\u2019une connexion depuis', who: 'Pour qui', appliesTo: 'S\u2019applique \u00e0',
        allExcept: 'Tout le monde sauf les utilisateurs choisis', only: 'Seulement les utilisateurs choisis',
        users: 'Utilisateurs choisis', what: 'Que bloquer',
        hide: 'Masquer des biblioth\u00e8ques enti\u00e8res', byVersion: 'Bloquer certaines versions',
        noResolution: 'Aucune (ne pas bloquer selon la r\u00e9solution)',
        ranges: 'Plages vid\u00e9o bloqu\u00e9es (HDR, Dolby Vision)',
        rangesHelp: 'Un \u00e9cran sans Dolby Vision affiche le profil 5 avec des couleurs fausses. Les autres vid\u00e9os Dolby Vision se lisent en g\u00e9n\u00e9ral en HDR10, en HLG ou en vid\u00e9o standard.',
        range_DolbyVision: 'Dolby Vision profil 5', range_DolbyVisionWithFallback: 'Autre Dolby Vision', range_Hdr10: 'HDR10 et HDR10+', range_Hlg: 'HLG',
        preset: 'R\u00e9solution bloqu\u00e9e', andAbove: '{0} et +', custom: 'Personnalis\u00e9e',
        librariesToHide: 'Biblioth\u00e8ques \u00e0 masquer', librariesLimit: 'Seulement dans ces biblioth\u00e8ques', limit: 'Seulement dans certaines biblioth\u00e8ques',
        none: 'aucun', search: 'Rechercher',
        width: 'Largeur \u00e0 partir de (0 : ignor\u00e9e)', height: 'Hauteur \u00e0 partir de (0 : ignor\u00e9e)',
        noLibrary: 'Choisissez au moins une biblioth\u00e8que, sinon cette r\u00e8gle ne bloque rien.',
        noZone: 'Choisissez au moins une zone, sinon cette r\u00e8gle ne s\u2019applique jamais.',
        noLimit: 'Aucune biblioth\u00e8que choisie : la r\u00e8gle s\u2019applique \u00e0 toutes.',
        noCriterion: 'Choisissez une r\u00e9solution ou une plage vid\u00e9o, sinon cette r\u00e8gle ne bloque rien.',
        fixRules: 'Une r\u00e8gle limit\u00e9e \u00e0 des biblioth\u00e8ques demande une r\u00e9solution ou une plage vid\u00e9o. Pour les masquer enti\u00e8res, choisissez \u00ab Masquer des biblioth\u00e8ques enti\u00e8res \u00bb.',
        unknown: 'Inconnu', save: 'Enregistrer',
        sumOff: 'd\u00e9sactiv\u00e9e', sumHides: 'masque {0}', sumFrom: '{0} bloqu\u00e9', sumOnly: 'seulement {0}', sumExcept: 'sauf {0}',
        fixZones: 'Corrigez les zones avant d\u2019enregistrer.',
        EmptyName: 'Donnez un nom \u00e0 la zone.',
        ReservedName: '{0} est une zone int\u00e9gr\u00e9e, choisissez un autre nom.',
        DuplicateName: 'Une autre zone s\u2019appelle d\u00e9j\u00e0 {0}.',
        NoSubnet: 'Ajoutez au moins une adresse ou un bloc CIDR.',
        InvalidSubnet: 'Ni une adresse ni un bloc CIDR : {0} (exemples : 192.168.1.20, 100.64.0.0/10).',
        zoneUnused: 'Aucune r\u00e8gle active ne s\u2019applique dans cette zone : les clients de ces adresses n\u2019ont aucune restriction.',
        zoneEverything: '{0} couvre toutes les adresses : plus aucun client n\u2019est en LAN ou Remote.',
        preview: 'Aper\u00e7u', previewHelp: 'Ce qu\u2019un utilisateur ne peut pas voir depuis une zone, d\u2019apr\u00e8s les r\u00e8gles enregistr\u00e9es.',
        zone: 'Zone', user: 'Utilisateur', computing: 'Calcul en cours...', previewFailed: 'L\u2019aper\u00e7u a \u00e9chou\u00e9, voir le journal du serveur.',
        movies: 'Films', series: 'S\u00e9ries', episodes: '\u00c9pisodes', otherVideos: 'Autres vid\u00e9os',
        removedVersions: 'Versions retir\u00e9es de titres qui restent visibles',
        hiddenLibraries: 'Biblioth\u00e8ques masqu\u00e9es', nothingHidden: 'Rien n\u2019est masqu\u00e9.',
        more: '{0} de plus : la recherche permet de les retrouver.', noMatch: 'Aucun r\u00e9sultat.',
        healthy: 'Tous les points d\u2019accroche sont en place.', unhealthy: 'PAS enti\u00e8rement actif, des clients peuvent voir des m\u00e9dias restreints',
        problems: 'Probl\u00e8mes de configuration', yourZone: 'Vous \u00eates connect\u00e9 depuis cette zone :'
    }
};

// The web client keeps the display language of the user on the document.
const t = (key, ...args) => {
    const language = (document.documentElement.lang || 'en').slice(0, 2).toLowerCase();
    return (strings[language] ?? strings.en)[key].replace(/\{(\d)\}/g, (_, i) => args[Number(i)]);
};

const escapeHtml = (value) => String(value ?? '')
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

// The server writes ids with or without dashes depending on the endpoint.
const normalizeId = (id) => String(id).replace(/-/g, '').toLowerCase();

const checkbox = (group, value, label, checked) => `
    <label class="checkboxContainer">
        <input is="emby-checkbox" type="checkbox" data-group="${group}" data-label="${escapeHtml(label)}" value="${escapeHtml(value)}" ${checked ? 'checked' : ''}>
        <span>${escapeHtml(label)}</span>
    </label>`;

// Selected values that no longer exist stay listed: saving must not silently widen or drop a rule.
const withUnknown = (options, selected) => {
    const known = new Set(options.map((o) => o.value));
    return options.concat(selected.filter((v) => !known.has(v)).map((v) => ({ value: v, label: `${t('unknown')} (${v})` })));
};

const checkboxes = (group, options, selected) =>
    withUnknown(options, selected).map((o) => checkbox(group, o.value, o.label, selected.includes(o.value))).join('');

// A folded list with a search box, so that dozens of users or libraries stay manageable.
const picker = (group, title, emptyText, options, selected) => `
    <details class="na-picker" data-title="${escapeHtml(title)}" data-empty="${escapeHtml(emptyText)}" style="margin-bottom: 1.5em">
        <summary style="cursor: pointer; padding: .5em 0"></summary>
        ${withUnknown(options, selected).length > searchThreshold
        ? `<div class="inputContainer"><input is="emby-input" type="text" class="na-search" label="${escapeHtml(t('search'))}"></div>` : ''}
        <div style="max-height: 20em; overflow-y: auto">${checkboxes(group, options, selected)}</div>
    </details>`;

const updateSummary = (details) => {
    const names = Array.from(details.querySelectorAll('[data-group]:checked'), (c) => c.dataset.label);
    const shown = names.length > 5 ? `${names.slice(0, 5).join(', ')} (+${names.length - 5})` : names.join(', ');
    details.querySelector('summary').textContent = `${details.dataset.title} : ${shown || details.dataset.empty}`;
};

const hasSize = (rule) => rule.MinWidth > 0 || rule.MinHeight > 0;

// How a saved rule reads: with no criterion on versions, it hides.
const savedMode = (rule) => (hasSize(rule) || rule.VideoRanges.length ? 'versions' : 'hide');

const presetOf = (rule, mode) => {
    // Switching a hiding rule to versions starts from 4K.
    if (!hasSize(rule)) {
        return mode === 'hide' ? '4k' : 'none';
    }

    return Object.keys(presets)
        .find((key) => presets[key].width === rule.MinWidth && presets[key].height === rule.MinHeight) ?? 'custom';
};

const option = (value, label, selected) => `<option value="${value}" ${value === selected ? 'selected' : ''}>${escapeHtml(label)}</option>`;

const input = (cls, label, value, type = 'text') => `
    <div class="inputContainer">
        <input is="emby-input" type="${type}" class="${cls}" label="${escapeHtml(label)}" value="${escapeHtml(value)}" ${type === 'number' ? 'min="0"' : ''}>
    </div>`;

const list = (title, items) => items.length
    ? `<p><b>${escapeHtml(title)}</b></p><ul>${items.map((i) => `<li>${escapeHtml(i)}</li>`).join('')}</ul>`
    : '';

const box = 'border: 1px solid rgba(128, 128, 128, .35); border-radius: .4em';

const tile = (count, label) => `
    <div style="${box}; padding: .8em 1em; min-width: 8em; flex: 1">
        <div style="font-size: 1.8em; font-weight: 600">${count}</div>
        <div style="opacity: .75">${escapeHtml(label)}</div>
    </div>`;

// Posters are requested without a token, like everywhere in the web client: the name stays readable if one
// is missing or refused.
const poster = (title) => `
    <div class="na-title" title="${escapeHtml(title.Name)}" style="min-width: 0">
        <div style="${box}; aspect-ratio: 2 / 3; overflow: hidden">
            <img loading="lazy" alt="" style="width: 100%; height: 100%; object-fit: cover"
                 src="${escapeHtml(ApiClient.getUrl(`Items/${title.Id}/Images/Primary`, { fillWidth: 200, quality: 80 }))}">
        </div>
        <div style="overflow: hidden; white-space: nowrap; text-overflow: ellipsis">${escapeHtml(title.Name)}</div>
        <div style="opacity: .6; font-size: .85em">${title.Year ?? '&nbsp;'}</div>
    </div>`;

const shelf = (label, total, matching, titles) => total ? `
    <details open style="margin-top: 1em">
        <summary style="cursor: pointer; padding: .5em 0"><b>${escapeHtml(label)}</b> (${total})</summary>
        <div style="display: grid; grid-template-columns: repeat(auto-fill, minmax(7em, 1fr)); gap: .8em; max-height: 32em; overflow-y: auto">
            ${titles.map(poster).join('')}
        </div>
        ${matching ? '' : `<p>${escapeHtml(t('noMatch'))}</p>`}
        ${matching > titles.length ? `<p>${escapeHtml(t('more', matching - titles.length))}</p>` : ''}
    </details>` : '';

// Apart from the rest, so that a search does not rebuild its own input.
const shelves = (preview) => shelf(t('movies'), preview.HiddenMovies, preview.MatchingMovies, preview.Movies)
    + shelf(t('series'), preview.HiddenSeries, preview.MatchingSeries, preview.Series);

const report = (preview) => {
    const tiles = [
        tile(preview.HiddenMovies, t('movies')),
        tile(preview.HiddenSeries, t('series')),
        tile(preview.HiddenEpisodes, t('episodes')),
        preview.HiddenVideos ? tile(preview.HiddenVideos, t('otherVideos')) : '',
        tile(preview.VersionsRemovedFromVisible, t('removedVersions'))
    ].join('');
    const libraries = preview.HiddenLibraries.length
        ? `<p><b>${escapeHtml(t('hiddenLibraries'))}</b> : ${escapeHtml(preview.HiddenLibraries.join(', '))}</p>` : '';
    const titles = preview.HiddenMovies + preview.HiddenSeries;

    return `<div style="display: flex; flex-wrap: wrap; gap: .8em; margin-top: 1em">${tiles}</div>${libraries}`
        + (titles > searchThreshold
            ? `<div class="inputContainer" style="margin-top: 1em"><input is="emby-input" type="text" class="na-titleSearch" label="${escapeHtml(t('search'))}"></div>` : '')
        + (titles ? '' : `<p>${escapeHtml(t('nothingHidden'))}</p>`)
        + `<div class="na-shelves">${shelves(preview)}</div>`;
};

export default function (view) {
    let configuration;
    // Rules unfolded by the user: a re-render must not fold them again.
    let openRules = new WeakSet();
    // The choice made in each rule: it cannot be told from a rule whose criteria are still to be picked.
    let modes = new WeakMap();
    const blockMode = (rule) => modes.get(rule) ?? savedMode(rule);
    let libraries = [];
    let users = [];

    const find = (selector) => view.querySelector(selector);

    // The name the rules know each zone by: the last valid one, so that a half-typed or clashing name never
    // rewrites them.
    let ruleNames = new WeakMap();

    const isFree = (name, zone) => Boolean(name)
        && !builtInZones.some((b) => b.toLowerCase() === name.toLowerCase())
        && !configuration.Zones.some((other) => other !== zone && other.Name.toLowerCase() === name.toLowerCase());

    const zoneNames = () => builtInZones.concat(configuration.Zones.map((z) => ruleNames.get(z)).filter(Boolean));

    const renderZones = () => {
        find('.na-zones').innerHTML = configuration.Zones.map((zone, i) => `
            <div class="paperList" style="padding: 1em; margin-bottom: 1em" data-zone="${i}">
                ${input('na-zoneName', t('name'), zone.Name)}
                ${input('na-zoneSubnets', t('subnets'), zone.Subnets.join(', '))}
                <div class="na-zoneIssues"></div>
                <button is="emby-button" type="button" class="raised na-removeZone"><span>${escapeHtml(t('removeZone'))}</span></button>
            </div>`).join('');
    };

    const hasCriterion = (element) => Number(element.querySelector('.na-minWidth').value) > 0
        || Number(element.querySelector('.na-minHeight').value) > 0
        || Boolean(element.querySelector('[data-group="range"]:checked'));

    // Saved as is, such a rule would hide its libraries whole instead of blocking some of their versions.
    const wouldHide = () => Array.from(view.querySelectorAll('[data-rule]'))
        .some((element) => element.querySelector('.na-block').value === 'versions' && !hasCriterion(element)
            && element.querySelector('.na-limit').checked && element.querySelector('[data-group="library"]:checked'));

    // Fields that depend on the choices made in a rule.
    const refreshRule = (element) => {
        const mode = element.querySelector('.na-block').value;
        const preset = element.querySelector('.na-preset').value;
        const custom = mode === 'versions' && preset === 'custom';
        element.querySelector('.na-versions').style.display = mode === 'versions' ? '' : 'none';
        element.querySelector('.na-size').style.display = custom ? '' : 'none';
        // Choosing "custom" then starts from the preset shown before.
        if (presets[preset]) {
            element.querySelector('.na-minWidth').value = presets[preset].width;
            element.querySelector('.na-minHeight').value = presets[preset].height;
        } else if (preset === 'none') {
            element.querySelector('.na-minWidth').value = 0;
            element.querySelector('.na-minHeight').value = 0;
        }

        // The libraries are what a hiding rule is about; a rule blocking versions only limits itself to some on demand.
        const limited = element.querySelector('.na-limit').checked;
        element.querySelector('.na-limitOption').style.display = mode === 'hide' ? 'none' : '';
        const libraryPicker = element.querySelector('.na-libraries');
        libraryPicker.style.display = mode === 'hide' || limited ? '' : 'none';
        const details = libraryPicker.querySelector('details');
        details.dataset.title = t(mode === 'hide' ? 'librariesToHide' : 'librariesLimit');
        details.dataset.empty = t('none');
        element.querySelectorAll('details').forEach(updateSummary);

        const warnings = [];
        if (!element.querySelector('[data-group="zone"]:checked')) {
            warnings.push(t('noZone'));
        }

        if (mode === 'hide' && !element.querySelector('[data-group="library"]:checked')) {
            warnings.push(t('noLibrary'));
        }

        if (mode === 'versions' && !hasCriterion(element)) {
            warnings.push(t('noCriterion'));
        }

        if (mode === 'versions' && limited && !element.querySelector('[data-group="library"]:checked')) {
            warnings.push(t('noLimit'));
        }

        element.querySelector('.na-warning').innerHTML = warnings.map((w) => `<p style="color: #f0a020">${escapeHtml(w)}</p>`).join('');
        summarize(element, warnings.length > 0);
    };

    // One line telling the rules apart while folded.
    const summarize = (element, hasWarning) => {
        const names = (group) => Array.from(element.querySelectorAll(`[data-group="${group}"]:checked`), (c) => c.dataset.label).join(', ');
        const parts = [names('zone')];

        const users = names('user');
        if (element.querySelector('.na-userMode').value === 'Only') {
            parts.push(t('sumOnly', users || t('none')));
        } else if (users) {
            parts.push(t('sumExcept', users));
        }

        const libraryNames = element.querySelector('.na-libraries').style.display === 'none' ? '' : names('library');
        if (element.querySelector('.na-block').value === 'hide') {
            parts.push(t('sumHides', libraryNames || t('none')));
        } else {
            const key = element.querySelector('.na-preset').value;
            const custom = `\u2265 ${element.querySelector('.na-minWidth').value || 0} \u00d7 ${element.querySelector('.na-minHeight').value || 0}`;
            const size = presets[key] ? t('andAbove', presets[key].label) : key === 'custom' ? custom : '';
            const blocked = [size, names('range')].filter(Boolean).join(', ');
            parts.push(blocked ? t('sumFrom', blocked) : '', libraryNames);
        }

        if (!element.querySelector('.na-ruleEnabled').checked) {
            parts.push(t('sumOff'));
        }

        element.querySelector('.na-ruleTitle').textContent =
            (hasWarning ? '\u26a0 ' : '') + (element.querySelector('.na-ruleName').value.trim() || t('newRule'));
        element.querySelector('.na-ruleSummary').textContent = parts.filter(Boolean).join(' \u00b7 ');
    };

    const renderRules = () => {
        const zoneOptions = zoneNames().map((z) => ({ value: z, label: z }));
        find('.na-rules').innerHTML = configuration.Rules.map((rule, i) => `
            <details class="paperList" style="padding: 1em; margin-bottom: 1em" data-rule="${i}" ${openRules.has(rule) ? 'open' : ''}>
                <summary style="cursor: pointer">
                    <b class="na-ruleTitle"></b>
                    <div class="na-ruleSummary" style="opacity: .7; margin-top: .3em"></div>
                </summary>
                <label class="checkboxContainer" style="margin-top: 1em">
                    <input is="emby-checkbox" type="checkbox" class="na-ruleEnabled" ${rule.Enabled ? 'checked' : ''}>
                    <span>${escapeHtml(t('enabled'))}</span>
                </label>
                ${input('na-ruleName', t('name'), rule.Name)}
                <p><b>${escapeHtml(t('from'))}</b></p>
                ${checkboxes('zone', zoneOptions, rule.Zones)}
                <p><b>${escapeHtml(t('who'))}</b></p>
                <div class="selectContainer">
                    <select is="emby-select" class="na-userMode" label="${escapeHtml(t('appliesTo'))}">
                        ${option('AllExcept', t('allExcept'), rule.UserMode)}
                        ${option('Only', t('only'), rule.UserMode)}
                    </select>
                </div>
                ${picker('user', t('users'), t('none'), users, rule.Users)}
                <div class="selectContainer">
                    <select is="emby-select" class="na-block" label="${escapeHtml(t('what'))}">
                        ${option('versions', t('byVersion'), blockMode(rule))}
                        ${option('hide', t('hide'), blockMode(rule))}
                    </select>
                </div>
                <div class="na-versions">
                    <div class="selectContainer">
                        <select is="emby-select" class="na-preset" label="${escapeHtml(t('preset'))}">
                            ${option('none', t('noResolution'), presetOf(rule, blockMode(rule)))}
                            ${Object.entries(presets).map(([key, p]) => option(key, `${t('andAbove', p.label)} (${p.width} \u00d7 ${p.height})`, presetOf(rule, blockMode(rule)))).join('')}
                            ${option('custom', t('custom'), presetOf(rule, blockMode(rule)))}
                        </select>
                    </div>
                    <div class="na-size">
                        ${input('na-minWidth', t('width'), rule.MinWidth, 'number')}
                        ${input('na-minHeight', t('height'), rule.MinHeight, 'number')}
                    </div>
                    <p><b>${escapeHtml(t('ranges'))}</b></p>
                    ${checkboxes('range', ranges.map((r) => ({ value: r, label: t(`range_${r}`) })), rule.VideoRanges)}
                    <p style="opacity: .7">${escapeHtml(t('rangesHelp'))}</p>
                </div>
                <div class="na-limitOption">
                    <label class="checkboxContainer">
                        <input is="emby-checkbox" type="checkbox" class="na-limit" ${blockMode(rule) === 'versions' && rule.Libraries.length ? 'checked' : ''}>
                        <span>${escapeHtml(t('limit'))}</span>
                    </label>
                </div>
                <div class="na-libraries">${picker('library', '', '', libraries, rule.Libraries)}</div>
                <div class="na-warning"></div>
                <button is="emby-button" type="button" class="raised na-removeRule"><span>${escapeHtml(t('removeRule'))}</span></button>
            </details>`).join('');
        view.querySelectorAll('[data-rule]').forEach(refreshRule);
    };

    // Reads the form back into the configuration, before any re-render and before saving.
    const collect = () => {
        configuration.Enabled = find('.na-enabled').checked;
        configuration.HideEmptyParents = find('.na-emptyParents').checked;

        const renames = new Map();
        view.querySelectorAll('[data-zone]').forEach((element) => {
            const zone = configuration.Zones[Number(element.dataset.zone)];
            const name = element.querySelector('.na-zoneName').value.trim();
            zone.Name = name;
            zone.Subnets = element.querySelector('.na-zoneSubnets').value.split(/[\s,;]+/).filter(Boolean);
        });

        configuration.Zones.forEach((zone) => {
            if (isFree(zone.Name, zone)) {
                const previous = ruleNames.get(zone);
                if (previous && previous !== zone.Name) {
                    renames.set(previous, zone.Name);
                }

                ruleNames.set(zone, zone.Name);
            }
        });

        view.querySelectorAll('[data-rule]').forEach((element) => {
            const rule = configuration.Rules[Number(element.dataset.rule)];
            if (element.open) {
                openRules.add(rule);
            } else {
                openRules.delete(rule);
            }

            const checked = (group) => Array.from(element.querySelectorAll(`[data-group="${group}"]:checked`), (c) => c.value);
            rule.Enabled = element.querySelector('.na-ruleEnabled').checked;
            rule.Name = element.querySelector('.na-ruleName').value.trim();
            rule.Zones = checked('zone').map((z) => renames.get(z) ?? z);
            rule.UserMode = element.querySelector('.na-userMode').value;
            rule.Users = checked('user');
            rule.Libraries = element.querySelector('.na-libraries').style.display === 'none' ? [] : checked('library');
            const hide = element.querySelector('.na-block').value === 'hide';
            modes.set(rule, hide ? 'hide' : 'versions');
            rule.VideoRanges = hide ? [] : checked('range');
            const size = (cls) => (hide ? 0 : Math.max(0, parseInt(element.querySelector(cls).value, 10) || 0));
            rule.MinWidth = size('.na-minWidth');
            rule.MinHeight = size('.na-minHeight');
        });
    };

    const translate = () => {
        view.querySelectorAll('[data-i18n]').forEach((element) => {
            element.textContent = t(element.dataset.i18n);
        });
        view.querySelectorAll('[data-i18n-label]').forEach((element) => {
            const text = t(element.dataset.i18nLabel);
            element.setAttribute('label', text);
            element.labelElement?.replaceChildren(text);
            element.parentElement.querySelector('.selectLabel')?.replaceChildren(text);
        });
    };

    // Shows what is wrong under each zone, and returns whether saving must wait.
    const checkZones = async () => {
        const issues = configuration.Zones.length ? await ApiClient.ajax({
            type: 'POST',
            url: ApiClient.getUrl('NetworkAccess/ValidateZones'),
            data: JSON.stringify(configuration.Zones),
            contentType: 'application/json',
            dataType: 'json'
        }) : [];

        view.querySelectorAll('[data-zone]').forEach((element) => {
            const index = Number(element.dataset.zone);
            const zone = configuration.Zones[index];
            const errors = issues.filter((i) => i.Zone === index).map((i) => t(i.Kind, i.Value));
            const warnings = zone.Subnets.filter((s) => s.endsWith('/0')).map((s) => t('zoneEverything', s));
            if (!errors.length && !configuration.Rules.some((r) => r.Enabled && r.Zones.includes(zone.Name))) {
                warnings.push(t('zoneUnused'));
            }

            element.querySelector('.na-zoneIssues').innerHTML =
                errors.map((e) => `<p style="color: #f44336">${escapeHtml(e)}</p>`).join('')
                + warnings.map((w) => `<p style="color: #f0a020">${escapeHtml(w)}</p>`).join('');
        });

        return issues.length > 0;
    };

    const renderPreviewZones = () => {
        const selected = find('.na-previewZone').value || 'Remote';
        find('.na-previewZone').innerHTML = zoneNames()
            .map((z) => `<option value="${escapeHtml(z)}" ${z === selected ? 'selected' : ''}>${escapeHtml(z)}</option>`).join('');
    };

    const render = () => {
        find('.na-enabled').checked = configuration.Enabled;
        find('.na-emptyParents').checked = configuration.HideEmptyParents;
        renderZones();
        renderRules();
        renderPreviewZones();
        checkZones();
    };

    const loadStatus = async () => {
        const status = await ApiClient.getJSON(ApiClient.getUrl('NetworkAccess/Status'));
        find('.na-status').innerHTML = (status.Healthy
            ? `<p>${escapeHtml(t('healthy'))}</p>`
            : list(t('unhealthy'), status.HookProblems))
            + list(t('problems'), status.ConfigurationProblems)
            + (status.Zone ? `<p>${escapeHtml(t('yourZone'))} <b>${escapeHtml(status.Zone)}</b></p>` : '');
    };

    const load = async () => {
        translate();
        Dashboard.showLoadingMsg();
        try {
            const [config, folders, allUsers] = await Promise.all([
                ApiClient.getPluginConfiguration(pluginId),
                ApiClient.getVirtualFolders(),
                ApiClient.getUsers()
            ]);
            configuration = config;
            openRules = new WeakSet(config.Rules.length === 1 ? config.Rules : []);
            ruleNames = new WeakMap();
            modes = new WeakMap();
            configuration.Zones.forEach((zone) => {
                if (isFree(zone.Name, zone)) {
                    ruleNames.set(zone, zone.Name);
                }
            });
            configuration.Rules.forEach((rule) => {
                rule.Users = rule.Users.map(normalizeId);
                rule.Libraries = rule.Libraries.map(normalizeId);
            });
            libraries = folders.map((f) => ({ value: normalizeId(f.ItemId), label: f.Name }));
            users = allUsers.map((u) => ({ value: normalizeId(u.Id), label: u.Name }));
            find('.na-previewUser').innerHTML = users
                .map((u) => `<option value="${escapeHtml(u.value)}">${escapeHtml(u.label)}</option>`).join('');
            find('.na-previewResult').innerHTML = '';
            render();
            await loadStatus();
        } finally {
            Dashboard.hideLoadingMsg();
        }
    };

    view.addEventListener('viewshow', load);

    find('.na-form').addEventListener('click', (event) => {
        const button = event.target.closest('button');
        if (!button || !configuration) {
            return;
        }

        const has = (cls) => button.classList.contains(cls);
        if (!has('na-addZone') && !has('na-removeZone') && !has('na-addRule') && !has('na-removeRule')) {
            return;
        }

        collect();
        if (has('na-addZone')) {
            configuration.Zones.push({ Name: '', Subnets: [] });
        } else if (has('na-removeZone')) {
            configuration.Zones.splice(Number(button.closest('[data-zone]').dataset.zone), 1);
        } else if (has('na-addRule')) {
            const rule = {
                Name: t('newRule'), Enabled: true, Zones: ['Remote'], UserMode: 'AllExcept',
                Users: [], Libraries: [], MinWidth: uhd.width, MinHeight: uhd.height, VideoRanges: []
            };
            configuration.Rules.push(rule);
            openRules.add(rule);
        } else {
            configuration.Rules.splice(Number(button.closest('[data-rule]').dataset.rule), 1);
        }

        render();
    });

    // A renamed zone must show under its new name in the rules. The zone fields are left in place, so that
    // the focus is not lost while filling them.
    find('.na-zones').addEventListener('change', () => {
        collect();
        renderRules();
        renderPreviewZones();
        checkZones();
    });

    find('.na-rules').addEventListener('change', (event) => {
        const rule = event.target.closest('[data-rule]');
        if (rule && !event.target.classList.contains('na-search')) {
            refreshRule(rule);
            collect();
            checkZones();
        }
    });

    find('.na-rules').addEventListener('input', (event) => {
        if (!event.target.classList.contains('na-search')) {
            return;
        }

        const term = event.target.value.toLocaleLowerCase();
        event.target.closest('details').querySelectorAll('[data-group]').forEach((box) => {
            const label = box.closest('label');
            label.style.display = label.textContent.toLocaleLowerCase().includes(term) ? '' : 'none';
        });
    });

    // Enter in a search box must not save.
    find('.na-form').addEventListener('keydown', (event) => {
        if (event.key === 'Enter' && event.target.classList.contains('na-search')) {
            event.preventDefault();
        }
    });

    find('.na-form').addEventListener('submit', async (event) => {
        event.preventDefault();
        if (!configuration) {
            return;
        }

        collect();
        if (await checkZones()) {
            Dashboard.alert(t('fixZones'));
            return;
        }

        if (wouldHide()) {
            Dashboard.alert(t('fixRules'));
            return;
        }

        Dashboard.showLoadingMsg();
        const result = await ApiClient.updatePluginConfiguration(pluginId, configuration);
        Dashboard.processPluginConfigurationUpdateResult(result);
        render();
        await loadStatus();
    });

    // The zone and user of the report on screen: a search must not mix in a selection made since.
    let previewed;
    // Only the answer to the latest request is shown.
    let latest = 0;
    let pause;

    const showPosters = (container) => container.querySelectorAll('img')
        .forEach((img) => img.addEventListener('error', () => img.remove()));

    const fetchPreview = (search) => ApiClient.getJSON(ApiClient.getUrl('NetworkAccess/Preview',
        search ? { ...previewed, search } : previewed));

    find('.na-preview').addEventListener('click', async () => {
        const output = find('.na-previewResult');
        const request = ++latest;
        clearTimeout(pause);
        previewed = { zone: find('.na-previewZone').value, userId: find('.na-previewUser').value };
        output.textContent = t('computing');
        try {
            const preview = await fetchPreview();
            if (request === latest) {
                output.innerHTML = report(preview);
                showPosters(output);
            }
        } catch {
            output.textContent = t('previewFailed');
        }
    });

    find('.na-previewResult').addEventListener('input', (event) => {
        if (!event.target.classList.contains('na-titleSearch')) {
            return;
        }

        const term = event.target.value.trim();
        clearTimeout(pause);
        pause = setTimeout(async () => {
            const request = ++latest;
            const preview = await fetchPreview(term);
            const container = find('.na-shelves');
            if (request === latest && container) {
                container.innerHTML = shelves(preview);
                showPosters(container);
            }
        }, 300);
    });
}
