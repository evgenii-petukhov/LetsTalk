import { describe, expect, it } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { ApiClient } from '../api-client/api-client';
import { ApiService } from '../services/api.service';
import { GraphqlApiService } from '../services/graphql-api.service';
import { provideApiMode } from './api-mode-provider';

describe('provideApiMode', () => {
    const configure = (mode: string) =>
        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(),
                { provide: ApiClient, useValue: {} },
                provideApiMode(mode),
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

    it.each(['', 'both', 'GraphQL', '{{apiMode}}', undefined])(
        'should fail at start on the mode %s',
        (mode) => {
            configure(mode as string);

            // any injection starts the application, which runs the initializers
            expect(() => TestBed.inject(ApiClient)).toThrowError(/apiMode/);
        },
    );
});
