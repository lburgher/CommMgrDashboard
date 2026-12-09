/** Text box value as a whole number (0 when empty). The server needs real numbers. */
function toInt(value) {
    const n = parseInt(value, 10);
    return isNaN(n) ? 0 : n;
}

/** Text box value as a whole number, or null when empty (Sort Key may be blank). */
function toIntOrNull(value) {
    const n = parseInt(value, 10);
    return isNaN(n) ? null : n;
}

/**
 * On a protected database (real production, such as Live), asks before an action that changes it.
 * Returns true to go ahead.
 */
function confirmProtected(what) {
    const cm = window.commMgr || {};
    if (!cm.isProtected || !cm.confirmOnProtected) return true;
    return window.confirm(`${what}\n\nThis is ${cm.label}: it changes the real production system.\n\nGo ahead?`);
}

/**
 * The browser tab's title: the dashboard tab first, then the database's environment,
 * e.g. "OBM | LIVE PROD - CommMgr", so several open dashboards can be told apart.
 */
function setPageTitle(tabName) {
    const cm = window.commMgr || {};
    const parts = [];
    if (tabName) parts.push(tabName);
    if (cm.envLabel) parts.push(cm.envLabel);
    document.title = parts.length ? `${parts.join(' | ')} - CommMgr` : 'CommMgr Dashboard';
}

const controller = 'Dashboard';
const descSort = 'DESC';
const ascSort = 'ASC';

var autoRefreshEnabled = false;
var autoRefreshTime = 5000; //milliseconds
var pageSize = 10;

var settingConfigured = false;
var mainTabTxt = 'Main Processes';
var miscTabTxt = 'MISC';
const containerClass = 'ibox';

var ajaxReq = '';
var currentRequest = null;
var sortMethod = descSort;
var sortOrder = 'created';
var pageNumber = 1;
var activeTab = '';

const loader = '<div class="loader"><i class= "fa fa-circle-o-notch fa-spin text-secondary"></i></div>';
var spinLoader = `<div class="cover-spin">${loader}</div>`;

/** Helps in preventing configuring double handlers for settings icon. */
var settingConfigured = false;

/** It helps in controlling configuring refresh next time. */
var settingBounded = false;

/** It helps in keeping check on next request until earlier is completed. */
var requestCompleted = true;

/** It helps in checking if Filter by is used by user once. */
var filterByUsedOnce = false;

var saveLastUsedFilter = false;

var dashboard = function () {

    var setRefreshIconAnimation = function () {

        $('.tab-refresh').addClass('rotate');
    },

        removeRefreshIconAnimation = function () {

            $('.tab-refresh').removeClass('rotate');
        },

        getMainProcesses = function () {

            const url = `/${controller}/GetMainProcesses`;

            currentRequest = $.ajax({
                url: url,
                type: 'GET',
                beforeSend: function () {
                    $('#mainProcesses').append(spinLoader);
                    setRefreshIconAnimation();
                    if (ajaxReq === 'ToCancelPrevReq' && currentRequest !== null) {
                        ajaxReq = '';
                        currentRequest.abort();
                    }
                },
                success: function (pageHtml) {
                    $('#mainProcesses').html(pageHtml);

                    requestCompleted = true;
                    removeRefreshIconAnimation();
                },
                error: function (xhr, ajaxOptions, error) {

                    if (xhr.abort().length === 0) {
                        const errorMsg = formatErrorMessage(xhr, error);

                        const msg = errorMsg ? errorMsg : 'Error occurred while fetching logs.';
                        showMessage(msg, 'error');
                    }

                    $('#mainProcesses').find('.cover-spin').remove();
                    requestCompleted = true;
                    removeRefreshIconAnimation();
                }
            });
        },

        getLogType = function ($container) {
            return ($($container).attr('log-type') || '').trim().toUpperCase();
        },

        getSortOrder = function ($container) {

            const container = $($container);

            sortOrder = sortOrder === '' ? container.find('thead th.active').attr('data-sortorder') : sortOrder;

            return sortOrder;
        },

        getProcessLogModel = function ($container) {
            const container = $($container);

            sortMethod = sortMethod === '' ? container.find('thead th.active').attr('data-sortmethod') : sortMethod;
            sortOrder = getSortOrder($container);

            const searchText = container.closest(`.${containerClass}`).find('.searchText').val();
            const filterDuration = parseInt(container.closest(`.${containerClass}`).find('.filterDuration').val());

            const pageNumberText = pageNumber >= 1 ? pageNumber : container.find('.page.active a').text();
            if (pageNumberText === undefined || pageNumberText === null || pageNumberText.length === 0) {
                pageNumber = 1;
            } else {
                pageNumber = parseInt(pageNumberText);
            }

            const model = {
                CommLogId: parseInt(container.attr('comm-log-id')),
                SearchText: searchText,
                SortOrder: sortOrder === undefined ? 'created' : sortOrder,
                SortMethod: sortMethod === undefined ? descSort : sortMethod,
                FilterDuration: filterDuration,
                PageNumber: pageNumber,
                PageSize: pageSize
            }

            return model;
        },

        configureSettingPopUp = function () {

            if (settingConfigured)
                return;

            $('.setting-icon').click(function () {
                $('.setting-popup').slideToggle();
            });

            $(document).on('click', function (event) {

                if (!$(event.target).closest('.setting-icon').length && !$(event.target).closest('#settingPopup').length) {
                    $('.setting-popup').hide('fast', function () {
                        $('.summer-note').summernote('destroy');
                    });
                    
                }
            });

            settingConfigured = true;
        },

        configureAutoRefresh = function (setting) {

            requestCompleted = true;

            autoRefreshEnabled = setting.EnableAutoRefresh;
            autoRefreshTime = parseInt(setting.AutoRefreshDuration) * 1000;

            if (autoRefreshEnabled) {

                console.log(`${setting.ProcessName} logs will be auto refreshed each ${setting.AutoRefreshDuration} seconds.`);

                setInterval(function () {

                    if (requestCompleted) {
                        refreshTab(0);
                    }
                },
                    autoRefreshTime);
            }
        },

        bindSettingPopUp = function (setting, resolve) {

            $('#hdnProcessName').val(setting.ProcessName);
            $('#processName').text(setting.ProcessName);
            $('#hdnCommLogId').val(setting.CommLogId);

            $('#cronExp').val(setting.CronExpression);
            $('#cronDesc').val(setting.CronDescription);

            $('#cronLabel').val(setting.CronTooltipLabel);
            $('#cronTooltip').val(setting.CronTooltipDescription);

            $('#apiOnHttp').val(setting.ApiOnHttp);
            $('#apiParameterTemplate').val(setting.ApiParameterTemplate);

            pageSize = setting.PageSize;
            $('#pageSize').val(pageSize);

            $('#dbSortKey').val(setting.SortKey);

            $('#enableAutoRefresh').attr('checked', setting.EnableAutoRefresh);
            $('#autoRefreshDuration').val(setting.AutoRefreshDuration);

            saveLastUsedFilter = setting.SaveLastUsedFilter;
            $('#saveLastUsedFilter').attr('checked', saveLastUsedFilter);

            $('#logsFilter').val(setting.FilterDuration);

            $('.filterDuration').val(setting.FilterDuration);

            $('#cronTooltip').summernote({'height': '100px'});

            if (!settingBounded) {
                configureAutoRefresh(setting);
                settingBounded = true;
            }

            configureSettingPopUp();

            // Finally resolve the promise.
            resolve();
        },

        fetchSettings = function (commLogId, resolve, reject) {

            $('.setting-icon').hide();
            $('.loading-settings').removeClass('d-none');

            const successCallback = (response) => {

                $('.setting-icon').show();
                $('.loading-settings').addClass('d-none');

                switch (response.Type) {
                    case 'Ok':
                        bindSettingPopUp(response.Data, resolve);
                        break;

                    case 'Error':
                        showMessage(response.ErrorMessage, 'error');
                        reject();
                        break;
                }
            }

            const errorCallback = (jqXhr, status, error) => {
                console.error(jqXhr);

                $('.setting-icon').show();
                $('.loading-settings').addClass('d-none');

                const errorMsg = formatErrorMessage(jqXhr, error);
                const msg = errorMsg ? errorMsg : `Error occurred while retrieving settings for current tab.`;
                showMessage(msg, 'error');

                reject();
            };

            const url = `/${controller}/GetLogSetting?commLogId=${commLogId}`;

            ajaxCall('GET', url, successCallback, errorCallback);
        },

        applySortCaret = function ($container) {

            // Remove any if already applied
            $('table th i.fa-caret-down').remove();
            $('table th i.fa-caret-up').remove();

            const caretClass = sortMethod === ascSort ? 'fa-caret-down' : 'fa-caret-up';

            const heading = $($container).find(`[data-sortorder='${sortOrder}']`);
            heading.append(`<i class="fa ${caretClass}" style="color:#56762c;"></i>`);
        },

        fetchProcessLogs = function ($container) {

            requestCompleted = false;

            const model = getProcessLogModel($container);

            const url = `/${controller}/GetProcessLogs`;

            currentRequest = $.ajax({
                url: url,
                type: 'POST',
                data: model,
                beforeSend: function () {
                    //$($container).append(spinLoader);
                    setRefreshIconAnimation();
                    //sortMethod = '';
                    //sortOrder = '';
                    pageNumber = 1;
                    if (ajaxReq === 'ToCancelPrevReq' && currentRequest !== null) {
                        ajaxReq = '';
                        currentRequest.abort();
                    }
                },
                success: function (pageHtml) {
                    $($container).html(pageHtml);
                    $($container).data('loaded', true);

                    applySortCaret($container);
                    requestCompleted = true;
                    removeRefreshIconAnimation();
                },
                error: function (xhr, ajaxOptions, error) {

                    // Switching tabs cancels the previous tab's request. That is not an error.
                    if (error === 'abort' || xhr.statusText === 'abort') {
                        $($container).find('.cover-spin').remove();
                        requestCompleted = true;
                        removeRefreshIconAnimation();
                        return;
                    }

                    const errorMsg = formatErrorMessage(xhr, error);
                    const msg = errorMsg ? errorMsg : `Error occurred while fetching ${$($container).attr('log-type')} logs.`;
                    showMessage(msg, 'error');

                    $($container).find('.cover-spin').remove();
                    requestCompleted = true;
                    removeRefreshIconAnimation();
                }
            });
        },

        /**
        * Get process logs, after retrieving the saved settings, for current tab/process.
        */
        getProcessLogs = function ($container, quiet = false) {

            const commLogId = $($container).attr('comm-log-id');

            // For Filter by: dropdown, we are not interested in overwriting settings
            // so that it can work properly. Therefore, we are using getSettingsFirst parameter.

            // quiet: the tab already shows its last logs, so refresh them without the grey overlay.
            if (!quiet) {
                $($container).append(spinLoader);
            }

            if (!filterByUsedOnce) {
                const promise = new Promise((resolve, reject) => {
                    fetchSettings(commLogId, resolve, reject);
                });

                promise.then(() => {
                    fetchProcessLogs($container);
                })
                    .catch(e => {
                        $($container).find('.cover-spin').remove();
                        showMessage(e.message, 'error');
                    });
            } else {
                fetchProcessLogs($container);
            }
        },

        bindMiscEndPoints = function ($this, endpoint) {

            ajaxReq = 'ToCancelPrevReq';

            const container = $($this).find('a').attr('href');

            const url = `/${controller}/GetMiscellaneousEndPoint`;

            currentRequest = $.ajax({
                url: url,
                type: 'GET',
                data: endpoint,
                beforeSend: function () {
                    $(container).append(loader);
                    setRefreshIconAnimation();
                    if (ajaxReq === 'ToCancelPrevReq' && currentRequest !== null) {
                        ajaxReq = '';
                        currentRequest.abort();
                    }
                },
                success: function (pageHtml) {
                    $(container).html(pageHtml);

                    removeRefreshIconAnimation();
                },
                error: function (jqXhr, ajaxOptions, error) {
                    if (jqXhr.abort().length === 0) {
                        const errorMsg = formatErrorMessage(jqXhr, error);

                        const msg = errorMsg ? errorMsg : 'Error occurred while fetching logs.';
                        showMessage(msg, 'error');

                        $(container).find('.cover-spin').remove();
                    }

                    removeRefreshIconAnimation();
                }
            });
        },

        sortProcessLogs = function ($this) {
            const container = $($this).closest(`.${containerClass}`).find('.ibox-content');
            sortMethod = $($this).attr('data-sortmethod');
            sortMethod = sortMethod === ''
                ? descSort
                : sortMethod === descSort ? ascSort : descSort;

            sortOrder = $($this).attr('data-sortorder');

            getProcessLogs(container);
        },

        searchProcessLog = function ($this) {
            const container = $($this).closest(`.${containerClass}`).find('.ibox-content');
            ajaxReq = 'ToCancelPrevReq';
            pageNumber = 1;

            getProcessLogs(container);
        },

        filterProcessWithFilterDuration = function ($this) {
            filterByUsedOnce = true;
            const container = $($this).closest(`.${containerClass}`).find('.ibox-content');
            getProcessLogs(container);
        },

        updateProcessStatus = function ($this) {

            const turningOn = $($this).is(':checked');
            const processType = $($this).closest('tr').data('type');
            if (!confirmProtected(`Turn ${turningOn ? 'ON' : 'OFF'} ${processType}?`)) {
                $($this).prop('checked', !turningOn);
                return;
            }

            const successCallback = (response) => {

                switch (response.Type) {
                    case 'Ok':
                        if (response.ErrorMessage) {
                            showMessage(response.ErrorMessage, 'warning');
                        } else {
                            if (response.Data) {
                                showMessage('Updated process status successfully!', 'success');
                            } else {
                                showMessage('Failed to update process status.', 'warning');
                            }
                        }
                        break;

                    case 'Error':
                        showMessage(response.ErrorMessage, 'error');
                        break;
                }
            }

            const errorCallback = (jqXhr, status, error) => {
                console.error(jqXhr);

                const errorMsg = formatErrorMessage(jqXhr, error);
                const msg = errorMsg ? errorMsg : `Error occurred while updating process.`;
                showMessage(msg, 'error');
            };

            const typeId = parseInt($($this).closest('tr').attr('data-typeid'));
            const status = $($this).closest('tr').find('input[type=checkbox]:checked').length > 0;
            const url = `/${controller}/UpdateProcessStatus?commLogId=${typeId}&status=${status}`;

            ajaxCall('GET', url, successCallback, errorCallback);
        },

        resetDefaults = function (logType) {

            ajaxReq = 'ToCancelPrevReq';

            // Set default sorting for each tab
            if (logType === 'QMSG')
                sortOrder = 'emailDate';
            else if (logType === 'QIVR' || logType === 'TRAK')
                sortOrder = 'dateAdd';
            else
                sortOrder = 'created';

            filterByUsedOnce = false;
        },

        /**
        * This method is called as soon as the tab is clicked. It fetches the logs for current tab or process.
        */
        fetchTabLogs = function ($this) {

            // Tab label and content both come from the same CommLog row (log-type / comm-log-id).
            const tabId = $($this).find('a').attr('href');
            const $container = $(tabId).find('.ibox-content');

            if ($container.data('loaded')) {
                // Visited before: its last logs are still showing. Put back its own sort and
                // page, then refresh quietly instead of blanking it with the loading overlay.
                restoreTabState($container);
                getProcessLogs($container, true);
            } else {
                resetDefaults(getLogType($container));
                getProcessLogs($container);
            }
        },

        /** Remembers a log tab's sort order when you leave it. */
        saveTabState = function ($li) {
            const $container = $($($li).find('a').attr('href')).find('.ibox-content');
            if ($container.length && $container.data('loaded')) {
                $container.data('state', { sortOrder: sortOrder, sortMethod: sortMethod });
            }
        },

        /** Puts back a log tab's sort order, and keeps the page it was on. */
        restoreTabState = function ($container) {
            ajaxReq = 'ToCancelPrevReq';
            filterByUsedOnce = false;

            const state = $($container).data('state');
            if (state) {
                sortOrder = state.sortOrder;
                sortMethod = state.sortMethod;
            } else {
                resetDefaults(getLogType($container));
            }

            // 0 = read the page number from the grid that is showing.
            pageNumber = 0;
        },

        /** The address that opens the dashboard on a given tab, such as /?tab=OBM. */
        /**
         * The address of this page on a tab (and database). In a pane, it stays embedded,
         * unless fullPage is true (opening it in a new browser tab gives the whole page).
         */
        tabUrl = function (tabName, db, fullPage = false) {
            const params = new URLSearchParams();
            const database = db || (window.commMgr || {}).db;
            if (database) params.set('db', database);
            if (tabName && tabName !== 'OVERVIEW') params.set('tab', tabName);
            if ((window.commMgr || {}).embed && !fullPage) params.set('embed', '1');
            const query = params.toString();
            return query ? `${window.location.pathname}?${query}` : window.location.pathname;
        },

        /** Database picker: open the chosen database on the same tab. */
        configureDatabasePicker = function () {
            $('#dbPicker').on('change', function () {
                const tabName = $('#tabList li.active').attr('data-tab-name');
                window.location.href = tabUrl(tabName, $(this).val());
            });

            // The page opens with the active databases; add the previous copies found on the servers.
            $.ajax({ url: `/${controller}/Databases`, type: 'GET' })
                .done(function (list) {
                    if (!Array.isArray(list) || list.length === 0) return;

                    const current = (window.commMgr || {}).db;
                    const $picker = $('#dbPicker').empty();
                    let $group = null, groupLabel = null;

                    list.forEach(function (d) {
                        if (d.EnvironmentLabel !== groupLabel) {
                            groupLabel = d.EnvironmentLabel;
                            $group = $('<optgroup>').attr('label', groupLabel).appendTo($picker);
                        }
                        $('<option>').val(d.Key).text(d.Label).prop('selected', d.Key === current).appendTo($group);
                    });
                });
        },

        /** Opens the tab named in the address (?tab=OBM, or #tab-23 from "Open link in new tab"). */
        selectInitialTab = function () {
            const params = new URLSearchParams(window.location.search);
            const wanted = (params.get('tab') || '').trim().toUpperCase();
            const hash = window.location.hash;

            let $a = $();
            if (wanted) {
                $('#tabList li[data-tab-name]').each(function () {
                    if (($(this).attr('data-tab-name') || '').trim().toUpperCase() === wanted) {
                        $a = $(this).find('a');
                        return false;
                    }
                });
            } else if (hash && hash.startsWith('#tab-')) {
                $a = $(`#tabList li a[href='${hash}']`);
            }

            if ($a.length && !$a.parent().hasClass('active')) {
                $a.trigger('click');
            }
        },

        changeExecuteStatus = function (executing, btnExecute) {

            if (executing) {
                $(btnExecute).find('span.spinner-border').removeClass('d-none');
                $(btnExecute).find("span:contains('Execute')").text('Executing');
                $(btnExecute).addClass('disabled');
            } else {
                $(btnExecute).find('span.spinner-border').addClass('d-none');
                $(btnExecute).find("span:contains('Executing')").text('Execute');
                $(btnExecute).removeClass('disabled');
            }
        },

        executeProcess = function ($this, debug) {

            if (!confirmProtected(`Run ${$($this).closest('tr').data('type')}?`)) return;

            changeExecuteStatus(true, $this);

            const type = $($this).closest('tr').data('type');
            $('#executeProcessModalTitle').text(`${type} Process Response`);
            $('#executeProcessModalBody').html(loader);
            $('#executeProcessModal').modal('show');

            const successCallback = (response) => {

                changeExecuteStatus(false, $this);

                switch (response.Type) {
                    case 'Ok':
                        if (response.ErrorMessage) {
                            showMessage(response.ErrorMessage, 'warning');
                        } else {
                            if (response.Data.length > 0) {
                                $('#executeProcessModalBody').html(response.Data);
                            } else {
                                $('#executeProcessModal').modal('hide');
                                showMessage('Entrypoint was executed but received no response.', 'warning');
                            }
                        }
                        break;

                    case 'Error':
                        $('#executeProcessModal').modal('hide');
                        showMessage(response.ErrorMessage, 'error');
                        break;
                }
            }

            const errorCallback = (jqXhr, status, error) => {
                console.error(jqXhr);

                changeExecuteStatus(false, $this);
                $('#executeProcessModal').modal('hide');

                const errorMsg = formatErrorMessage(jqXhr, error);
                const msg = errorMsg ? errorMsg : `Error occurred while executing process`;
                showMessage(msg, 'error');
            };

            const typeId = parseInt($($this).closest('tr').data('typeid'));
            const params = $($this).closest('tr').find('.run-params').val().replace(/[&]/g, '~,~').replace(/[?]/g, '');
            const url = `/${controller}/ExecuteProcess?commLogId=${typeId}&debug=${debug}&qParams=${params}`;
            ajaxCall('GET', url, successCallback, errorCallback);
        },

        executeEndpoint = function ($this, name, path, debug) {

            changeExecuteStatus(true, $this);

            $('#executeProcessModalTitle').text(`${name} entrypoint '${path}' response`);
            $('#executeProcessModalBody').html(loader);
            $('#executeProcessModal').modal('show');

            const successCallback = (response) => {

                changeExecuteStatus(false, $this);

                switch (response.Type) {
                    case 'Ok':
                        if (response.ErrorMessage) {
                            showMessage(response.ErrorMessage, 'warning');
                        } else {
                            if (response.Data.length > 0) {
                                $('#executeProcessModalBody').html(response.Data);
                            } else {
                                $('#executeProcessModal').modal('hide');
                                showMessage('Entrypoint was executed but received no response.', 'warning');
                            }
                        }
                        break;

                    case 'Error':
                        $('#executeProcessModal').modal('hide');
                        showMessage(response.ErrorMessage, 'error');
                        break;
                }
            }

            const errorCallback = (jqXhr, status, error) => {
                console.error(jqXhr);

                changeExecuteStatus(false, $this);
                $('#executeProcessModal').modal('hide');

                const errorMsg = formatErrorMessage(jqXhr, error);
                const msg = errorMsg ? errorMsg : `Error occurred while executing entrypoint '${name}-${path}'`;
                showMessage(msg, 'error');
            };

            const url = `/${controller}/ExecuteEndpoint?path=${path}&debug=${debug}`;
            ajaxCall('GET', url, successCallback, errorCallback);
        },

        changePage = function () {
            $('body').on('click',
                '.pagination li',
                function () {
                    const $this = $(this);
                    const container = $this.closest(`.ibox-content`);

                    if ($this.hasClass('page')) {
                        var pageNumberText = $this.find('a').text();
                        if (pageNumberText === 'First') {
                            pageNumberText = '1';
                        } else if (pageNumberText === 'Last') {
                            pageNumberText = $this.closest('ul').data('last');
                        }
                        pageNumber = parseInt(pageNumberText);
                    } else if ($this.hasClass('PagedList-skipToPrevious')) {
                        const pageNumberText = $this.closest('.pagination').find('li.active a').text();
                        pageNumber = parseInt(pageNumberText) - 1;
                    } else if ($this.hasClass('PagedList-skipToNext')) {
                        const pageNumberText = $this.closest('.pagination').find('li.active a').text();
                        pageNumber = parseInt(pageNumberText) + 1;
                    }

                    setTimeout(() => {
                        getProcessLogs(container);
                    }, 500);
                });
        },

        refreshTab = function (type) {

            ajaxReq = 'ToCancelPrevReq';
            activeTab = $('#tabList li.active a').attr('href');

            if (activeTab === '#tab-1') {
                getMainProcesses();
            } else if (activeTab !== '#tab-11') {
                const container = $(`${activeTab} .ibox-content`);

                if ($(`${activeTab} .searchText`).val().length <= 0 || type === 1) {
                    // Refresh in place; the spinning refresh icon shows it is working.
                    getProcessLogs(container, container.data('loaded') === true);
                }
            }

            if (type === 1 && getLogType($(`${activeTab} .ibox-content`)) === 'QIVR') {
                $(`a[href='${activeTab}']`).closest('li').trigger('click');
            }
        },

        manualRefreshTab = function () {
            refreshTab(1);
        },

        showOrHideSettingAndRefreshIcons = function ($this) {

            const $tab = $($this);
            // Setting icon
            if ($tab.hasClass('has-settings')) {
                $('.setting-icon').removeClass('d-none');
            } else {
                $('.setting-icon').addClass('d-none');
            }

            // Refresh icon
            if ($tab.hasClass('has-refresh')) {
                $('.refresh-icon').removeClass('d-none');
            } else {
                $('.refresh-icon').addClass('d-none');
            }
        },

        changeButtonStatus = function (executing, btnExecute) {

            if (executing) {
                $(btnExecute).find('span.spinner-border').removeClass('d-none');
                $(btnExecute).find("span:contains('Save')").text('Saving');
                $(btnExecute).addClass('disabled');
            } else {
                $(btnExecute).find('span.spinner-border').addClass('d-none');
                $(btnExecute).find("span:contains('Saving')").text('Save');
                $(btnExecute).removeClass('disabled');
            }
        },

        saveSettings = function ($this) {

            if (!confirmProtected(`Save the settings for ${$('#hdnProcessName').val()}?`)) return;

            let toolTipcontent = $('.summer-note').summernote('code');
            const data = {
                'CommLogId': toInt($('#hdnCommLogId').val()),
                'ProcessName': $('#hdnProcessName').val(),
                'CronExpression': $('#cronExp').val(),
                'CronDescription': $('#cronDesc').val(),
                'CRONTooltipLabel': $('#cronLabel').val(),
                'CRONTooltipDescription': toolTipcontent,
                'ApiOnHttp': $('#apiOnHttp').val(),
                'ApiParameterTemplate': $('#apiParameterTemplate').val(),
                'PageSize': toInt($('#pageSize').val()),
                'SortKey': toIntOrNull($('#dbSortKey').val()),
                'EnableAutoRefresh': $('#enableAutoRefresh').is(':checked'),
                'AutoRefreshDuration': toInt($('#autoRefreshDuration').val()),
                'SaveLastUsedFilter': $('#saveLastUsedFilter').is(':checked'),
                'FilterDuration': toInt($('#logsFilter').val()),
            };

            const defaultErrorMsg = 'Error occurred while saving settings.';
            changeButtonStatus(true, $this);

            const successCallback = (response) => {
                changeButtonStatus(false, $this);

                switch (response.Type) {
                    case 'Ok':
                        if (response.Data) {
                            showMessage(response.SuccessMessage, 'success');

                            // Close the form
                            $('.setting-popup').slideToggle();

                            saveLastUsedFilter = data.SaveLastUsedFilter;

                            // Reset the auto-refresh and filter duration
                            configureAutoRefresh(data);
                            $('#filterDuration').val(data.FilterDuration);
                        } else {
                            showMessage(response.ErrorMessage, 'error');
                        }
                        break;

                    case 'Error':
                        showMessage(response.ErrorMessage, 'error');
                        break;
                }
            }

            const errorCallback = (jqXhr, status, error) => {
                console.error(jqXhr);
                changeButtonStatus(false, $this);

                const errorMsg = formatErrorMessage(jqXhr, error);
                const msg = errorMsg ? errorMsg : defaultErrorMsg;
                showMessage(msg, 'error');
            };

            ajaxCall('POST', `/${controller}/UpdateLogSetting`, successCallback, errorCallback, data);
        },

        saveFilterForSetting = function ($this) {

            let toolTipcontent = $('.summer-note').summernote('code');
            const data = {
                'CommLogId': toInt($('#hdnCommLogId').val()),
                'ProcessName': $('#hdnProcessName').val(),
                'CronExpression': $('#cronExp').val(),
                'CronDescription': $('#cronDesc').val(),
                'CRONTooltipLabel': $('#cronLabel').val(),
                'CRONTooltipDescription': toolTipcontent,
                'ApiOnHttp': $('#apiOnHttp').val(),
                'ApiParameterTemplate': $('#apiParameterTemplate').val(),
                'PageSize': toInt($('#pageSize').val()),
                'SortKey': toIntOrNull($('#dbSortKey').val()),
                'EnableAutoRefresh': $('#enableAutoRefresh').is(':checked'),
                'AutoRefreshDuration': toInt($('#autoRefreshDuration').val()),
                'SaveLastUsedFilter': $('#saveLastUsedFilter').is(':checked'),
                'FilterDuration': toInt($($this).val())
            };

            const defaultErrorMsg = `Error occurred while saving filter for ${data.FilterDuration}.`;

            const successCallback = (response) => {

                switch (response.Type) {
                    case 'Ok':
                        if (response.Data) {
                            $('#logsFilter').val(data.FilterDuration);
                        } else {
                            showMessage(response.ErrorMessage, 'error');
                        }
                        break;

                    case 'Error':
                        showMessage(response.ErrorMessage, 'error');
                        break;
                }
            }

            const errorCallback = (jqXhr, status, error) => {
                console.error(jqXhr);
                changeButtonStatus(false, $this);

                const errorMsg = formatErrorMessage(jqXhr, error);
                const msg = errorMsg ? errorMsg : defaultErrorMsg;
                showMessage(msg, 'error');
            };

            ajaxCall('POST', `/${controller}/UpdateLogSetting`, successCallback, errorCallback, data);
        },

        closeSettingPopUp = function () {
            let toolTipcontent = $('.summer-note').summernote('code');
            $('.summer-note').summernote('destroy');
            $('.setting-popup').slideToggle();
        },

        /**
         * The tab picker: choosing a tab clicks it in the (hidden) row of tabs, so everything
         * a tab click did before still happens. The tab click keeps the picker in step.
         */
        configureTabPicker = function () {
            $('#tabPicker').on('change', function () {
                const $a = $(`#tabList li[data-tab-name='${$(this).val()}'] a`);
                if ($a.length) $a.trigger('click');
            });

            // Hovering over the picker shows the selected tab's schedule description: the same
            // popup the tabs showed (label as the title, formatted description below it).
            // The list's own options can only show plain text, so each gets its label as a tooltip.
            const selectedTab = () => $(`#tabList li[data-tab-name='${$('#tabPicker').val()}']`);
            $('#tabPicker').popover({
                html: true,
                trigger: 'hover',
                placement: 'bottom',
                container: 'body',
                title: function () {
                    const $li = selectedTab();
                    return $li.attr('data-original-title') || $li.attr('title') || '';
                },
                content: function () {
                    const id = selectedTab().attr('data-description');
                    return id ? ($(id).html() || '').trim() : '';
                }
            });
            // Tabs without a description (MONITOR, OVERVIEW ...) show nothing.
            $('#tabPicker').on('show.bs.popover', function (e) {
                const $li = selectedTab();
                const id = $li.attr('data-description');
                const hasText = ($li.attr('data-original-title') || $li.attr('title') || '').trim() ||
                                (id ? ($(id).html() || '').trim() : '');
                if (!hasText) e.preventDefault();
            });
            // Out of the way while the list is open or a tab is being picked.
            $('#tabPicker').on('mousedown change keydown', function () { $(this).popover('hide'); });

            // The settings box opens just under its button, wherever the button is.
            $('.setting-icon').on('click', function () {
                const $page = $('#page-wrapper');
                const top = $(this).offset().top - ($page.length ? $page.offset().top : 0) + $(this).outerHeight() + 8;
                $('.setting-popup').css('top', `${Math.max(0, top)}px`);
            });
        },

        /** Opens the current tab as a full page in a new browser tab. */
        openTabInNewWindow = function () {
            const tabName = $('#tabList li.active').attr('data-tab-name');
            window.open(tabUrl(tabName, null, true), '_blank');
        },

        init = function () {

            getMainProcesses();
            changePage();

            $('#tabList li a').click(function (e) {
                e.preventDefault();
                const $this = $(this);
                const tabName = $this.parent().attr('data-tab-name');

                // Ctrl+click opens this tab in a new browser tab instead.
                if (e.ctrlKey || e.metaKey) {
                    e.stopImmediatePropagation();
                    window.open(tabUrl(tabName, null, true), '_blank');
                    return false;
                }

                const $previous = $this.closest('ul').find('li.active');
                if ($previous.length && $previous[0] !== $this.parent()[0]) {
                    saveTabState($previous);
                }

                $this.closest('ul').find('.active').removeClass('active');
                $this.parent().addClass('active');

                // Keep the address in step, so Refresh or a bookmark comes back to this tab.
                window.history.replaceState(null, '', tabUrl(tabName));
                setPageTitle(tabName);
                $('#tabPicker').val(tabName);

                showOrHideSettingAndRefreshIcons($this);
                ajaxReq = 'ToCancelPrevReq';
            });

            // Middle-click opens this tab in a new browser tab.
            $('#tabList li a').on('auxclick', function (e) {
                if (e.button !== 1) return;
                e.preventDefault();
                e.stopImmediatePropagation();
                window.open(tabUrl($(this).parent().attr('data-tab-name'), null, true), '_blank');
                return false;
            });
            $('.dashboard-popover').popover({
                html: true,
                trigger:'hover',
                content: function () {
                    // Return HTML from hidden element
                    let contentId = $(this).data("description");
                    let content = $($(contentId).html());
                    return content.length > 0 ? content : $(contentId).html();
                },
                placement: 'bottom'
            });
            $('.dashboard-tooltip').tooltip({
                placement: 'bottom'
            });
            $('.filterDuration').on('change', function () {

                if (saveLastUsedFilter) {
                    saveFilterForSetting(this);
                }

                filterProcessWithFilterDuration($(this));
            });

            configureDatabasePicker();
            configureTabPicker();

            // Open the tab named in the address, if any.
            selectInitialTab();
            setPageTitle($('#tabList li.active').attr('data-tab-name'));
        };

    return {
        init: init,
        sortProcessLogs: sortProcessLogs,
        searchProcessLog: searchProcessLog,
        updateProcessStatus: updateProcessStatus,
        fetchTabLogs: fetchTabLogs,
        executeProcess: executeProcess,
        bindMiscEndPoints: bindMiscEndPoints,
        executeEndpoint: executeEndpoint,
        manualRefreshTab: manualRefreshTab,
        openTabInNewWindow: openTabInNewWindow,

        closeSettingPopUp: closeSettingPopUp,
        saveSettings: saveSettings
    };
}();
