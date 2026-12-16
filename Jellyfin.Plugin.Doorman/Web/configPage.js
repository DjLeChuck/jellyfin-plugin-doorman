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
        status: 'Status', general: 'General', colon: ': ',
        warning: 'Warning', error: 'Error', previewReady: 'Preview ready.', matches: 'Matching titles: {0}',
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
        hide: 'Hide libraries or tags', byVersion: 'Block some versions',
        noResolution: 'None (do not block by resolution)',
        ranges: 'Blocked video ranges (HDR, Dolby Vision)',
        rangesHelp: 'Without Dolby Vision support, a screen shows profile 5 with wrong colors. Other Dolby Vision videos can usually be played as HDR10, HLG or standard video.',
        range_DolbyVision: 'Dolby Vision profile 5', range_DolbyVisionWithFallback: 'Other Dolby Vision', range_Hdr10: 'HDR10 and HDR10+', range_Hlg: 'HLG',
        preset: 'Blocked resolution', andAbove: '{0} and above', custom: 'Custom',
        librariesToHide: 'Libraries to hide', librariesLimit: 'Only in these libraries', limit: 'Only in some libraries',
        tagsToHide: 'Tags to hide', tagsLimit: 'Only with these tags', limitTags: 'Only with some tags',
        anyTag: 'any', moreTags: '{0} more: use the search to find them.',
        noTarget: 'Select at least one library or one tag, otherwise this rule blocks nothing.',
        noTagLimit: 'No tag selected: the rule applies whatever the tags.',
        tagsHelp: 'An item with any of these tags is targeted, as is everything below it: the episodes of a tagged series, the videos of a tagged folder. Tagging a collection does not reach its movies.',
        tagged: 'tag {0}', tagInLibraries: '{0} in {1}',
        none: 'none', search: 'Search',
        width: 'Width from (0: not used)', height: 'Height from (0: not used)',
        noZone: 'Select at least one zone, otherwise this rule never applies.',
        noLimit: 'No library selected: the rule applies to all of them.',
        noCriterion: 'Choose a resolution or a video range, otherwise this rule blocks nothing.',
        fixRules: 'A rule limited to libraries or tags needs a resolution or a video range. To hide them whole, choose "Hide libraries or tags".',
        unknown: 'Unknown', save: 'Save',
        sumOff: 'disabled', sumHides: 'hides {0}', sumFrom: '{0} blocked', sumOnly: 'only {0}', sumExcept: 'except {0}',
        fixZones: 'Fix the zones before saving.',
        loadFailed: 'The configuration could not be loaded, see the server log. Reload the page to try again.',
        statusFailed: 'The status could not be loaded, see the server log.',
        zonesFailed: 'The zones could not be checked, see the server log.',
        zonesFailedSave: 'Nothing was saved: the zones could not be checked, see the server log.',
        saveFailed: 'The configuration could not be saved, see the server log.',
        searchFailed: 'The search failed, see the server log.',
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
        problems: 'Configuration problems', indexError: 'The index could not be built. Zones with rules are refused, or keep the previous restrictions', yourZone: 'You are connected from this zone',
        undeclaredProxy: 'Jellyfin does not know the proxy {0}: the clients behind it are placed in a zone from its address, not from theirs. If it is your reverse proxy, add it to the known proxies (Dashboard, Networking) and restart Jellyfin.'
    },
    fr: {
        intro: 'Limite ce que les clients voient et lisent, selon l\u2019endroit d\u2019o\u00f9 ils se connectent et leur utilisateur. Les r\u00e8gles ne font que restreindre : elles s\u2019additionnent.',
        status: '\u00c9tat', general: 'G\u00e9n\u00e9ral', colon: '\u00a0: ',
        warning: 'Attention', error: 'Erreur', previewReady: 'Aper\u00e7u pr\u00eat.', matches: 'Titres trouv\u00e9s\u00a0: {0}',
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
        hide: 'Masquer des biblioth\u00e8ques ou des tags', byVersion: 'Bloquer certaines versions',
        noResolution: 'Aucune (ne pas bloquer selon la r\u00e9solution)',
        ranges: 'Plages vid\u00e9o bloqu\u00e9es (HDR, Dolby Vision)',
        rangesHelp: 'Un \u00e9cran sans Dolby Vision affiche le profil 5 avec des couleurs fausses. Les autres vid\u00e9os Dolby Vision se lisent en g\u00e9n\u00e9ral en HDR10, en HLG ou en vid\u00e9o standard.',
        range_DolbyVision: 'Dolby Vision profil 5', range_DolbyVisionWithFallback: 'Autre Dolby Vision', range_Hdr10: 'HDR10 et HDR10+', range_Hlg: 'HLG',
        preset: 'R\u00e9solution bloqu\u00e9e', andAbove: '{0} et +', custom: 'Personnalis\u00e9e',
        librariesToHide: 'Biblioth\u00e8ques \u00e0 masquer', librariesLimit: 'Seulement dans ces biblioth\u00e8ques', limit: 'Seulement dans certaines biblioth\u00e8ques',
        tagsToHide: 'Tags \u00e0 masquer', tagsLimit: 'Seulement avec ces tags', limitTags: 'Seulement avec certains tags',
        anyTag: 'tous', moreTags: '{0} de plus : la recherche permet de les retrouver.',
        noTarget: 'Choisissez au moins une biblioth\u00e8que ou un tag, sinon cette r\u00e8gle ne bloque rien.',
        noTagLimit: 'Aucun tag choisi : la r\u00e8gle s\u2019applique quels que soient les tags.',
        tagsHelp: 'Un \u00e9l\u00e9ment qui porte l\u2019un de ces tags est vis\u00e9, ainsi que tout ce qu\u2019il contient : les \u00e9pisodes d\u2019une s\u00e9rie tagu\u00e9e, les vid\u00e9os d\u2019un dossier tagu\u00e9. Taguer une collection n\u2019atteint pas ses films.',
        tagged: 'tag {0}', tagInLibraries: '{0} dans {1}',
        none: 'aucun', search: 'Rechercher',
        width: 'Largeur \u00e0 partir de (0 : ignor\u00e9e)', height: 'Hauteur \u00e0 partir de (0 : ignor\u00e9e)',
        noZone: 'Choisissez au moins une zone, sinon cette r\u00e8gle ne s\u2019applique jamais.',
        noLimit: 'Aucune biblioth\u00e8que choisie : la r\u00e8gle s\u2019applique \u00e0 toutes.',
        noCriterion: 'Choisissez une r\u00e9solution ou une plage vid\u00e9o, sinon cette r\u00e8gle ne bloque rien.',
        fixRules: 'Une r\u00e8gle limit\u00e9e \u00e0 des biblioth\u00e8ques ou des tags demande une r\u00e9solution ou une plage vid\u00e9o. Pour les masquer enti\u00e8rement, choisissez \u00ab Masquer des biblioth\u00e8ques ou des tags \u00bb.',
        unknown: 'Inconnu', save: 'Enregistrer',
        sumOff: 'd\u00e9sactiv\u00e9e', sumHides: 'masque {0}', sumFrom: '{0} bloqu\u00e9', sumOnly: 'seulement {0}', sumExcept: 'sauf {0}',
        fixZones: 'Corrigez les zones avant d\u2019enregistrer.',
        loadFailed: 'La configuration n\u2019a pas pu \u00eatre charg\u00e9e, voir le journal du serveur. Rechargez la page pour r\u00e9essayer.',
        statusFailed: 'L\u2019\u00e9tat n\u2019a pas pu \u00eatre charg\u00e9, voir le journal du serveur.',
        zonesFailed: 'Les zones n\u2019ont pas pu \u00eatre v\u00e9rifi\u00e9es, voir le journal du serveur.',
        zonesFailedSave: 'Rien n\u2019a \u00e9t\u00e9 enregistr\u00e9 : les zones n\u2019ont pas pu \u00eatre v\u00e9rifi\u00e9es, voir le journal du serveur.',
        saveFailed: 'La configuration n\u2019a pas pu \u00eatre enregistr\u00e9e, voir le journal du serveur.',
        searchFailed: 'La recherche a \u00e9chou\u00e9, voir le journal du serveur.',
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
        problems: 'Probl\u00e8mes de configuration', indexError: 'L\u2019index n\u2019a pas pu \u00eatre construit. Les zones vis\u00e9es par une r\u00e8gle sont refus\u00e9es, ou gardent les restrictions pr\u00e9c\u00e9dentes', yourZone: 'Vous \u00eates connect\u00e9 depuis cette zone',
        undeclaredProxy: 'Jellyfin ne conna\u00eet pas le proxy {0} : les clients qui passent par lui sont class\u00e9s d\u2019apr\u00e8s son adresse et non la leur. Si c\u2019est votre reverse proxy, ajoutez-le aux proxys connus (Tableau de bord, R\u00e9seau) et red\u00e9marrez Jellyfin.'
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

// Tags compare as on the server: case, accents and punctuation do not count.
const cleanTag = (tag) => tag.normalize('NFD').replace(/\p{Mn}/gu, '').toLowerCase()
    .replace(/[^\p{L}\p{N}\s]/gu, ' ').replace(/\s+/g, ' ').trim();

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

const fieldset = (title, content) => `
    <fieldset style="border: 0; margin: 0; padding: 0; min-width: 0">
        <legend style="padding: 0; margin: 1em 0; font-weight: bold">${escapeHtml(title)}</legend>
        ${content}
    </fieldset>`;

// A folded list with a search box, so that dozens of users or libraries stay manageable.
const picker = (group, title, emptyText, options, selected) => `
    <details class="dm-picker" data-title="${escapeHtml(title)}" data-empty="${escapeHtml(emptyText)}" style="margin-bottom: 1.5em">
        <summary style="cursor: pointer; padding: .5em 0"></summary>
        ${withUnknown(options, selected).length > searchThreshold
        ? `<div class="inputContainer"><input is="emby-input" type="text" class="dm-search" label="${escapeHtml(t('search'))}"></div>` : ''}
        <div class="dm-options" role="group" style="max-height: 20em; overflow-y: auto">${checkboxes(group, options, selected)}</div>
    </details>`;

const updateSummary = (details) => {
    const names = Array.from(details.querySelectorAll('[data-group]:checked'), (c) => c.dataset.label);
    const shown = names.length > 5 ? `${names.slice(0, 5).join(', ')} (+${names.length - 5})` : names.join(', ');
    details.querySelector('summary').textContent = `${details.dataset.title}${t('colon')}${shown || details.dataset.empty}`;
    details.querySelector('.dm-options').setAttribute('aria-label', details.dataset.title);
};

// Metadata providers bring thousands of tags: only the selection and the first matches are built.
const tagLimit = 50;
const tagOptions = (tags, selected, term) => {
    const others = tags.filter((o) => !selected.includes(o.value) && o.label.toLocaleLowerCase().includes(term));
    const chosen = withUnknown(tags, selected).filter((o) => selected.includes(o.value));
    return chosen.concat(others.slice(0, tagLimit))
        .map((o) => checkbox('tag', o.value, o.label, selected.includes(o.value))).join('')
        + (others.length > tagLimit ? `<p>${escapeHtml(t('moreTags', others.length - tagLimit))}</p>` : '');
};

const tagPicker = (tags, selected) => `
    <details class="dm-picker" style="margin-bottom: 1.5em">
        <summary style="cursor: pointer; padding: .5em 0"></summary>
        <p style="opacity: .7">${escapeHtml(t('tagsHelp'))}</p>
        ${tags.length > searchThreshold
        ? `<div class="inputContainer"><input is="emby-input" type="text" class="dm-search dm-tagSearch" label="${escapeHtml(t('search'))}"></div>` : ''}
        <div class="dm-tagOptions dm-options" role="group" style="max-height: 20em; overflow-y: auto">${tagOptions(tags, selected, '')}</div>
    </details>`;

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

// The kind is written out and the text keeps the color of the theme: the colored edge is only a reminder.
const notice = (kind, text) => `<p style="border-left: .25em solid ${kind === 'error' ? '#f44336' : '#f0a020'}; padding-left: .7em">`
    + `<b>${escapeHtml(t(kind) + t('colon'))}</b>${escapeHtml(text)}</p>`;
const failure = (key) => notice('error', t(key));

// A live region is read again each time it is written: only write what changed.
const show = (element, html) => {
    if (element.shown !== html) {
        element.shown = html;
        element.innerHTML = html;
    }
};

const box = 'border: 1px solid rgba(128, 128, 128, .35); border-radius: .4em';

const tile = (count, label) => `
    <div style="${box}; padding: .8em 1em; min-width: 8em; flex: 1">
        <div style="font-size: 1.8em; font-weight: 600">${count}</div>
        <div style="opacity: .75">${escapeHtml(label)}</div>
    </div>`;

// Posters are requested without a token, like everywhere in the web client: the name stays readable if one
// is missing or refused.
const poster = (title) => `
    <div class="dm-title" title="${escapeHtml(title.Name)}" style="min-width: 0">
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
        ? `<p><b>${escapeHtml(t('hiddenLibraries'))}</b>${escapeHtml(t('colon') + preview.HiddenLibraries.join(', '))}</p>` : '';
    const titles = preview.HiddenMovies + preview.HiddenSeries;

    return `<div style="display: flex; flex-wrap: wrap; gap: .8em; margin-top: 1em">${tiles}</div>${libraries}`
        + (titles > searchThreshold
            ? `<div class="inputContainer" style="margin-top: 1em"><input is="emby-input" type="text" class="dm-titleSearch" label="${escapeHtml(t('search'))}"></div>` : '')
        + (titles ? '' : `<p>${escapeHtml(t('nothingHidden'))}</p>`)
        + `<div class="dm-shelves">${shelves(preview)}</div>`;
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
    let tags = [];
    let savedZones = [];
    const keepSavedZones = (zones) => {
        savedZones = [...new Set(builtInZones.concat(zones.map((z) => z.Name).filter(Boolean)))];
    };

    const find = (selector) => view.querySelector(selector);

    // The name the rules know each zone by: the last valid one, so that a half-typed or clashing name never
    // rewrites them.
    let ruleNames = new WeakMap();

    const isFree = (name, zone) => Boolean(name)
        && !builtInZones.some((b) => b.toLowerCase() === name.toLowerCase())
        && !configuration.Zones.some((other) => other !== zone && other.Name.toLowerCase() === name.toLowerCase());

    const zoneNames = () => builtInZones.concat(configuration.Zones.map((z) => ruleNames.get(z)).filter(Boolean));

    const renderZones = () => {
        find('.dm-zones').innerHTML = configuration.Zones.map((zone, i) => `
            <div class="paperList" style="padding: 1em; margin-bottom: 1em" data-zone="${i}">
                ${input('dm-zoneName', t('name'), zone.Name)}
                ${input('dm-zoneSubnets', t('subnets'), zone.Subnets.join(', '))}
                <div class="dm-zoneIssues" aria-live="polite"></div>
                <button is="emby-button" type="button" class="raised dm-removeZone"><span>${escapeHtml(t('removeZone'))}</span></button>
            </div>`).join('');
    };

    const hasCriterion = (element) => Number(element.querySelector('.dm-minWidth').value) > 0
        || Number(element.querySelector('.dm-minHeight').value) > 0
        || Boolean(element.querySelector('[data-group="range"]:checked'));

    // Saved as is, such a rule would hide its libraries or tags whole instead of blocking some of their versions.
    const wouldHide = () => Array.from(view.querySelectorAll('[data-rule]'))
        .some((element) => element.querySelector('.dm-block').value === 'versions' && !hasCriterion(element)
            && ((element.querySelector('.dm-limit').checked && element.querySelector('[data-group="library"]:checked'))
                || (element.querySelector('.dm-limitTags').checked && element.querySelector('[data-group="tag"]:checked'))));

    // Fields that depend on the choices made in a rule.
    const refreshRule = (element) => {
        const mode = element.querySelector('.dm-block').value;
        const preset = element.querySelector('.dm-preset').value;
        const custom = mode === 'versions' && preset === 'custom';
        element.querySelector('.dm-versions').style.display = mode === 'versions' ? '' : 'none';
        element.querySelector('.dm-size').style.display = custom ? '' : 'none';
        // Choosing "custom" then starts from the preset shown before.
        if (presets[preset]) {
            element.querySelector('.dm-minWidth').value = presets[preset].width;
            element.querySelector('.dm-minHeight').value = presets[preset].height;
        } else if (preset === 'none') {
            element.querySelector('.dm-minWidth').value = 0;
            element.querySelector('.dm-minHeight').value = 0;
        }

        // Libraries and tags are what a hiding rule is about; a rule blocking versions only limits itself to some on demand.
        const limited = element.querySelector('.dm-limit').checked;
        const limitedTags = element.querySelector('.dm-limitTags').checked;
        element.querySelectorAll('.dm-limitOption').forEach((o) => { o.style.display = mode === 'hide' ? 'none' : ''; });
        const libraryPicker = element.querySelector('.dm-libraries');
        libraryPicker.style.display = mode === 'hide' || limited ? '' : 'none';
        const tagList = element.querySelector('.dm-tags');
        tagList.style.display = mode === 'hide' || limitedTags ? '' : 'none';

        // With tags, the libraries of a hiding rule only say where to look.
        const tagged = Boolean(element.querySelector('[data-group="tag"]:checked'));
        const libraryDetails = libraryPicker.querySelector('details');
        libraryDetails.dataset.title = t(mode === 'hide' && !tagged ? 'librariesToHide' : 'librariesLimit');
        libraryDetails.dataset.empty = t('none');
        const tagDetails = tagList.querySelector('details');
        tagDetails.dataset.title = t(mode === 'hide' ? 'tagsToHide' : 'tagsLimit');
        tagDetails.dataset.empty = t('none');
        element.querySelectorAll('details').forEach(updateSummary);

        const warnings = [];
        if (!element.querySelector('[data-group="zone"]:checked')) {
            warnings.push(t('noZone'));
        }

        if (mode === 'hide' && !tagged && !element.querySelector('[data-group="library"]:checked')) {
            warnings.push(t('noTarget'));
        }

        if (mode === 'versions' && !hasCriterion(element)) {
            warnings.push(t('noCriterion'));
        }

        if (mode === 'versions' && limited && !element.querySelector('[data-group="library"]:checked')) {
            warnings.push(t('noLimit'));
        }

        if (mode === 'versions' && limitedTags && !tagged) {
            warnings.push(t('noTagLimit'));
        }

        show(element.querySelector('.dm-warning'), warnings.map((w) => notice('warning', w)).join(''));
        summarize(element, warnings.length > 0);
    };

    // One line telling the rules apart while folded.
    const summarize = (element, hasWarning) => {
        const names = (group) => Array.from(element.querySelectorAll(`[data-group="${group}"]:checked`), (c) => c.dataset.label).join(', ');
        const parts = [names('zone')];

        const users = names('user');
        if (element.querySelector('.dm-userMode').value === 'Only') {
            parts.push(t('sumOnly', users || t('none')));
        } else if (users) {
            parts.push(t('sumExcept', users));
        }

        const shown = (container, group) => (element.querySelector(container).style.display === 'none' ? '' : names(group));
        const libraryNames = shown('.dm-libraries', 'library');
        const tagNames = shown('.dm-tags', 'tag');
        const tagPart = tagNames ? t('tagged', tagNames) : '';
        if (element.querySelector('.dm-block').value === 'hide') {
            const hidden = tagPart && libraryNames ? t('tagInLibraries', tagPart, libraryNames) : tagPart || libraryNames;
            parts.push(t('sumHides', hidden || t('none')));
        } else {
            const key = element.querySelector('.dm-preset').value;
            const custom = `\u2265 ${element.querySelector('.dm-minWidth').value || 0} \u00d7 ${element.querySelector('.dm-minHeight').value || 0}`;
            const size = presets[key] ? t('andAbove', presets[key].label) : key === 'custom' ? custom : '';
            const blocked = [size, names('range')].filter(Boolean).join(', ');
            parts.push(blocked ? t('sumFrom', blocked) : '', libraryNames, tagPart);
        }

        if (!element.querySelector('.dm-ruleEnabled').checked) {
            parts.push(t('sumOff'));
        }

        element.querySelector('.dm-ruleTitle').textContent =
            (hasWarning ? '\u26a0 ' : '') + (element.querySelector('.dm-ruleName').value.trim() || t('newRule'));
        element.querySelector('.dm-ruleSummary').textContent = parts.filter(Boolean).join(' \u00b7 ');
    };

    const renderRules = () => {
        const zoneOptions = zoneNames().map((z) => ({ value: z, label: z }));
        find('.dm-rules').innerHTML = configuration.Rules.map((rule, i) => `
            <details class="paperList" style="padding: 1em; margin-bottom: 1em" data-rule="${i}" ${openRules.has(rule) ? 'open' : ''}>
                <summary style="cursor: pointer">
                    <b class="dm-ruleTitle"></b>
                    <div class="dm-ruleSummary" style="opacity: .7; margin-top: .3em"></div>
                </summary>
                <label class="checkboxContainer" style="margin-top: 1em">
                    <input is="emby-checkbox" type="checkbox" class="dm-ruleEnabled" ${rule.Enabled ? 'checked' : ''}>
                    <span>${escapeHtml(t('enabled'))}</span>
                </label>
                ${input('dm-ruleName', t('name'), rule.Name)}
                ${fieldset(t('from'), checkboxes('zone', zoneOptions, rule.Zones))}
                <p><b>${escapeHtml(t('who'))}</b></p>
                <div class="selectContainer">
                    <select is="emby-select" class="dm-userMode" label="${escapeHtml(t('appliesTo'))}">
                        ${option('AllExcept', t('allExcept'), rule.UserMode)}
                        ${option('Only', t('only'), rule.UserMode)}
                    </select>
                </div>
                ${picker('user', t('users'), t('none'), users, rule.Users)}
                <div class="selectContainer">
                    <select is="emby-select" class="dm-block" label="${escapeHtml(t('what'))}">
                        ${option('versions', t('byVersion'), blockMode(rule))}
                        ${option('hide', t('hide'), blockMode(rule))}
                    </select>
                </div>
                <div class="dm-versions">
                    <div class="selectContainer">
                        <select is="emby-select" class="dm-preset" label="${escapeHtml(t('preset'))}">
                            ${option('none', t('noResolution'), presetOf(rule, blockMode(rule)))}
                            ${Object.entries(presets).map(([key, p]) => option(key, `${t('andAbove', p.label)} (${p.width} \u00d7 ${p.height})`, presetOf(rule, blockMode(rule)))).join('')}
                            ${option('custom', t('custom'), presetOf(rule, blockMode(rule)))}
                        </select>
                    </div>
                    <div class="dm-size">
                        ${input('dm-minWidth', t('width'), rule.MinWidth, 'number')}
                        ${input('dm-minHeight', t('height'), rule.MinHeight, 'number')}
                    </div>
                    ${fieldset(t('ranges'), checkboxes('range', ranges.map((r) => ({ value: r, label: t(`range_${r}`) })), rule.VideoRanges))}
                    <p style="opacity: .7">${escapeHtml(t('rangesHelp'))}</p>
                </div>
                <div class="dm-limitOption">
                    <label class="checkboxContainer">
                        <input is="emby-checkbox" type="checkbox" class="dm-limit" ${blockMode(rule) === 'versions' && rule.Libraries.length ? 'checked' : ''}>
                        <span>${escapeHtml(t('limit'))}</span>
                    </label>
                </div>
                <div class="dm-libraries">${picker('library', '', '', libraries, rule.Libraries)}</div>
                <div class="dm-limitOption">
                    <label class="checkboxContainer">
                        <input is="emby-checkbox" type="checkbox" class="dm-limitTags" ${blockMode(rule) === 'versions' && rule.Tags.length ? 'checked' : ''}>
                        <span>${escapeHtml(t('limitTags'))}</span>
                    </label>
                </div>
                <div class="dm-tags">${tagPicker(tags, rule.Tags)}</div>
                <div class="dm-warning" aria-live="polite"></div>
                <button is="emby-button" type="button" class="raised dm-removeRule"><span>${escapeHtml(t('removeRule'))}</span></button>
            </details>`).join('');
        view.querySelectorAll('[data-rule]').forEach(refreshRule);
    };

    // Reads the form back into the configuration, before any re-render and before saving.
    const collect = () => {
        configuration.Enabled = find('.dm-enabled').checked;
        configuration.HideEmptyParents = find('.dm-emptyParents').checked;

        const renames = new Map();
        view.querySelectorAll('[data-zone]').forEach((element) => {
            const zone = configuration.Zones[Number(element.dataset.zone)];
            const name = element.querySelector('.dm-zoneName').value.trim();
            zone.Name = name;
            zone.Subnets = element.querySelector('.dm-zoneSubnets').value.split(/[\s,;]+/).filter(Boolean);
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
            rule.Enabled = element.querySelector('.dm-ruleEnabled').checked;
            rule.Name = element.querySelector('.dm-ruleName').value.trim();
            rule.Zones = checked('zone').map((z) => renames.get(z) ?? z);
            rule.UserMode = element.querySelector('.dm-userMode').value;
            rule.Users = checked('user');
            rule.Libraries = element.querySelector('.dm-libraries').style.display === 'none' ? [] : checked('library');
            rule.Tags = element.querySelector('.dm-tags').style.display === 'none' ? [] : checked('tag');
            const hide = element.querySelector('.dm-block').value === 'hide';
            modes.set(rule, hide ? 'hide' : 'versions');
            rule.VideoRanges = hide ? [] : checked('range');
            const size = (cls) => (hide ? 0 : Math.max(0, parseInt(element.querySelector(cls).value, 10) || 0));
            rule.MinWidth = size('.dm-minWidth');
            rule.MinHeight = size('.dm-minHeight');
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

    // Checks may overlap, and their issues point at zones by position: only the latest answer is shown.
    let zoneCheck = 0;

    // Shows what is wrong under each zone. Returns whether saving must wait, or null if the server could not say.
    const checkZones = async (zones = configuration.Zones) => {
        const request = ++zoneCheck;
        let issues = [];
        try {
            if (zones.length) {
                issues = await ApiClient.ajax({
                    type: 'POST',
                    url: ApiClient.getUrl('Doorman/ValidateZones'),
                    data: JSON.stringify(zones),
                    contentType: 'application/json',
                    dataType: 'json'
                });
            }
        } catch (error) {
            console.error(error);
            if (request === zoneCheck) {
                view.querySelectorAll('.dm-zoneIssues').forEach((element) => show(element, ''));
                show(find('.dm-zonesError'), failure('zonesFailed'));
            }

            return null;
        }

        if (request === zoneCheck) {
            show(find('.dm-zonesError'), '');
            view.querySelectorAll('[data-zone]').forEach((element) => {
                const index = Number(element.dataset.zone);
                const zone = configuration.Zones[index];
                const errors = issues.filter((i) => i.Zone === index).map((i) => t(i.Kind, i.Value));
                const warnings = zone.Subnets.filter((s) => s.endsWith('/0')).map((s) => t('zoneEverything', s));
                if (!errors.length && !configuration.Rules.some((r) => r.Enabled && r.Zones.includes(zone.Name))) {
                    warnings.push(t('zoneUnused'));
                }

                show(element.querySelector('.dm-zoneIssues'),
                    errors.map((e) => notice('error', e)).join('') + warnings.map((w) => notice('warning', w)).join(''));
            });
        }

        return issues.length > 0;
    };

    const renderPreviewZones = () => {
        const current = find('.dm-previewZone').value;
        const selected = savedZones.includes(current) ? current : 'Remote';
        find('.dm-previewZone').innerHTML = savedZones
            .map((z) => `<option value="${escapeHtml(z)}" ${z === selected ? 'selected' : ''}>${escapeHtml(z)}</option>`).join('');
    };

    const render = () => {
        find('.dm-enabled').checked = configuration.Enabled;
        find('.dm-emptyParents').checked = configuration.HideEmptyParents;
        renderZones();
        renderRules();
        renderPreviewZones();
        checkZones();
    };

    const loadStatus = async () => {
        let status;
        try {
            status = await ApiClient.getJSON(ApiClient.getUrl('Doorman/Status'));
        } catch (error) {
            console.error(error);
            show(find('.dm-status'), failure('statusFailed'));
            return;
        }

        const proxy = status.UndeclaredProxy ? notice('warning', t('undeclaredProxy', status.UndeclaredProxy)) : '';
        show(find('.dm-status'), proxy + (status.Healthy
            ? `<p>${escapeHtml(t('healthy'))}</p>`
            : list(t('unhealthy'), status.HookProblems))
            + list(t('indexError'), status.IndexError ? [status.IndexError] : [])
            + list(t('problems'), status.ConfigurationProblems)
            + (status.Zone ? `<p>${escapeHtml(t('yourZone') + t('colon'))}<b>${escapeHtml(status.Zone)}</b></p>` : ''));
    };

    // Without a configuration there is nothing to edit: an empty form must not be offered for saving.
    const showEditor = (shown) => view.querySelectorAll('.dm-form, .dm-previewSection')
        .forEach((element) => { element.style.display = shown ? '' : 'none'; });

    const load = async () => {
        translate();
        Dashboard.showLoadingMsg();
        find('.dm-loadError').innerHTML = '';
        try {
            const [config, folders, allUsers, allTags] = await Promise.all([
                ApiClient.getPluginConfiguration(pluginId),
                ApiClient.getVirtualFolders(),
                ApiClient.getUsers(),
                ApiClient.getJSON(ApiClient.getUrl('Doorman/Tags'))
            ]);
            configuration = config;
            keepSavedZones(config.Zones);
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
                // Another spelling of a tag must find its entry instead of showing as unknown.
                rule.Tags = rule.Tags.map((tag) => allTags.find((known) => cleanTag(known) === cleanTag(tag)) ?? tag);
            });
            tags = allTags.map((tag) => ({ value: tag, label: tag }));
            libraries = folders.map((f) => ({ value: normalizeId(f.ItemId), label: f.Name }));
            users = allUsers.map((u) => ({ value: normalizeId(u.Id), label: u.Name }));
            find('.dm-previewUser').innerHTML = users
                .map((u) => `<option value="${escapeHtml(u.value)}">${escapeHtml(u.label)}</option>`).join('');
            find('.dm-previewResult').innerHTML = '';
            render();
            showEditor(true);
            await loadStatus();
        } catch (error) {
            console.error(error);
            configuration = undefined;
            showEditor(false);
            show(find('.dm-status'), '');
            find('.dm-loadError').innerHTML = failure('loadFailed');
        } finally {
            Dashboard.hideLoadingMsg();
        }
    };

    view.addEventListener('viewshow', load);

    find('.dm-form').addEventListener('click', (event) => {
        const button = event.target.closest('button');
        if (!button || !configuration) {
            return;
        }

        const has = (cls) => button.classList.contains(cls);
        if (!has('dm-addZone') && !has('dm-removeZone') && !has('dm-addRule') && !has('dm-removeRule')) {
            return;
        }

        collect();
        if (has('dm-addZone')) {
            configuration.Zones.push({ Name: '', Subnets: [] });
        } else if (has('dm-removeZone')) {
            configuration.Zones.splice(Number(button.closest('[data-zone]').dataset.zone), 1);
        } else if (has('dm-addRule')) {
            const rule = {
                Name: t('newRule'), Enabled: true, Zones: ['Remote'], UserMode: 'AllExcept',
                Users: [], Libraries: [], Tags: [], MinWidth: uhd.width, MinHeight: uhd.height, VideoRanges: []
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
    find('.dm-zones').addEventListener('change', () => {
        collect();
        renderRules();
        checkZones();
    });

    find('.dm-rules').addEventListener('change', (event) => {
        const rule = event.target.closest('[data-rule]');
        if (rule && !event.target.classList.contains('dm-search')) {
            refreshRule(rule);
            collect();
            checkZones();
        }
    });

    find('.dm-rules').addEventListener('input', (event) => {
        if (!event.target.classList.contains('dm-search')) {
            return;
        }

        const term = event.target.value.toLocaleLowerCase();
        if (event.target.classList.contains('dm-tagSearch')) {
            const output = event.target.closest('details').querySelector('.dm-tagOptions');
            const selected = Array.from(output.querySelectorAll('[data-group]:checked'), (c) => c.value);
            output.innerHTML = tagOptions(tags, selected, term);
            return;
        }

        event.target.closest('details').querySelectorAll('[data-group]').forEach((box) => {
            const label = box.closest('label');
            label.style.display = label.textContent.toLocaleLowerCase().includes(term) ? '' : 'none';
        });
    });

    // Enter in a search box must not save.
    find('.dm-form').addEventListener('keydown', (event) => {
        if (event.key === 'Enter' && event.target.classList.contains('dm-search')) {
            event.preventDefault();
        }
    });

    find('.dm-form').addEventListener('submit', async (event) => {
        event.preventDefault();
        if (!configuration) {
            return;
        }

        collect();
        const hides = wouldHide();
        // What is saved must be what has been checked.
        const checked = JSON.parse(JSON.stringify(configuration));
        // A change made while waiting would be neither saved nor kept by the redraw that follows.
        find('.dm-form').inert = true;
        Dashboard.showLoadingMsg();
        try {
            const invalid = await checkZones(checked.Zones);
            if (invalid !== false) {
                Dashboard.alert(t(invalid ? 'fixZones' : 'zonesFailedSave'));
                return;
            }

            if (hides) {
                Dashboard.alert(t('fixRules'));
                return;
            }

            const result = await ApiClient.updatePluginConfiguration(pluginId, checked);
            Dashboard.processPluginConfigurationUpdateResult(result);
            keepSavedZones(checked.Zones);
            // The report on screen follows the previous rules, and may be about a zone that is gone.
            latest++;
            clearTimeout(pause);
            previewed = undefined;
            find('.dm-previewResult').innerHTML = '';
            announce('');
        } catch (error) {
            console.error(error);
            Dashboard.alert(t('saveFailed'));
            return;
        } finally {
            find('.dm-form').inert = false;
            Dashboard.hideLoadingMsg();
        }

        render();
        await loadStatus();
    });

    // The zone and user of the report on screen: a search must not mix in a selection made since.
    let previewed;
    // Only the answer to the latest request is shown.
    let latest = 0;
    let pause;

    const announce = (text) => show(find('.dm-previewStatus'), escapeHtml(text));

    const showPosters = (container) => container.querySelectorAll('img')
        .forEach((img) => img.addEventListener('error', () => img.remove()));

    const fetchPreview = (search) => ApiClient.getJSON(ApiClient.getUrl('Doorman/Preview',
        search ? { ...previewed, search } : previewed));

    find('.dm-preview').addEventListener('click', async () => {
        const output = find('.dm-previewResult');
        const request = ++latest;
        clearTimeout(pause);
        previewed = { zone: find('.dm-previewZone').value, userId: find('.dm-previewUser').value };
        output.textContent = t('computing');
        announce(t('computing'));
        try {
            const preview = await fetchPreview();
            if (request === latest) {
                output.innerHTML = report(preview);
                showPosters(output);
                announce(t('previewReady'));
            }
        } catch (error) {
            console.error(error);
            if (request === latest) {
                output.innerHTML = failure('previewFailed');
                announce(t('previewFailed'));
            }
        }
    });

    find('.dm-previewResult').addEventListener('input', (event) => {
        if (!event.target.classList.contains('dm-titleSearch')) {
            return;
        }

        const term = event.target.value.trim();
        clearTimeout(pause);
        pause = setTimeout(async () => {
            const request = ++latest;
            let html;
            let outcome;
            try {
                const preview = await fetchPreview(term);
                html = shelves(preview);
                outcome = t('matches', preview.MatchingMovies + preview.MatchingSeries);
            } catch (error) {
                console.error(error);
                html = failure('searchFailed');
                outcome = t('searchFailed');
            }

            const container = find('.dm-shelves');
            if (request === latest && container) {
                container.innerHTML = html;
                showPosters(container);
                announce(outcome);
            }
        }, 300);
    });
}
