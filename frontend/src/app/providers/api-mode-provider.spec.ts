import { describe, expect, it } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { ApiClient } from '../api-client/api-client';
import { ApiService } from '../services/api.service';
import { GraphqlApiService } from '../services/graphql-api.service';
import { GraphqlNotificationsService } from '../services/graphql-notifications.service';
import { NotificationsTransport } from '../services/notifications-transport';
import { SignalrService } from '../services/signalr.service';
import { provideApiMode } from './api-mode-provider';

describe('provideApiMode', () => {
    const signalrService = {};
    const graphqlNotificationsService = {};
    const configure = (mode: string) =>
        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(),
                { provide: ApiClient, useValue: {} },
                provideApiMode(mode),
                { provide: SignalrService, useValue: signalrService },
                {
                    provide: GraphqlNotificationsService,
                    useValue: graphqlNotificationsService,
                },
            ],
        });

    it('should be REST in development', () => {
        expect(environment.apiMode).toBe('rest');
    });

    it('should provide the REST service in REST mode', () => {
        configure('rest');

        const service = TestBed.inject(ApiService);

        expect(service).toBeInstanceOf(ApiService);
        expect(service).not.toBeInstanceOf(GraphqlApiService);
    });

    it('should provide the GraphQL service in GraphQL mode', () => {
        configure('graphql');

        expect(TestBed.inject(ApiService)).toBeInstanceOf(GraphqlApiService);
    });

    it.each([
        ['rest', signalrService],
        ['graphql', graphqlNotificationsService],
    ])('should receive notifications the %s way', (mode, transport) => {
        configure(mode);

        expect(TestBed.inject(NotificationsTransport)).toBe(transport);
    });

    it.each(['', 'both', 'GraphQL', '{{apiMode}}', undefined])(
        'should fail at start on the mode %s',
        (mode) => {
            configure(mode as string);

            // any injection starts the application, which runs the initializers
            expect(() => TestBed.inject(ApiClient)).toThrowError(/apiMode/);
        },
    );
});
